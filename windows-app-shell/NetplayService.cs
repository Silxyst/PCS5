// language: C#, file: windows-app-shell/NetplayService.cs, target: PCS5 Online Co-op / Local Netplay Host (Stream + Player 2 Controller Bridge)
using System.Drawing;
using System.Drawing.Imaging;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PCS5;

public sealed class NetplayService : IDisposable
{
    private readonly Func<Rectangle?> _captureRectProvider;
    private readonly Action<ushort, byte, byte, byte, byte>? _onPlayer2Input;
    private readonly object _gate = new();
    private readonly object _jpegGate = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private volatile bool _hosting;
    private int _port = 5255;
    private string _roomCode = "";
    private string _connectedPeer = "";
    private DateTimeOffset _lastPeerPing = DateTimeOffset.MinValue;
    private readonly ImageCodecInfo? _jpegCodec;
    private readonly EncoderParameters _jpegParams;

    public bool IsHosting => _hosting;

    public NetplayService(Func<Rectangle?> captureRectProvider, Action<ushort, byte, byte, byte, byte>? onPlayer2Input = null)
    {
        _captureRectProvider = captureRectProvider;
        _onPlayer2Input = onPlayer2Input;
        _jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
        _jpegParams = new EncoderParameters(1);
        _jpegParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 62L);
    }

    public object GetStatus()
    {
        bool peerActive = (DateTimeOffset.UtcNow - _lastPeerPing).TotalSeconds < 6;
        var ips = GetLocalAndVpnIps();
        string primaryIp = ips.FirstOrDefault() ?? "127.0.0.1";
        return new
        {
            hosting = _hosting,
            port = _port,
            roomCode = _roomCode,
            inviteUrl = _hosting ? $"http://{primaryIp}:{_port}/" : "",
            ips,
            peerConnected = _hosting && peerActive,
            peerName = peerActive ? _connectedPeer : "",
        };
    }

    public object StartHost(int port = 5255)
    {
        lock (_gate)
        {
            if (_hosting) return GetStatus();
            _port = Math.Clamp(port, 1024, 65000);
            _roomCode = $"PCS5-{Random.Shared.Next(1000, 9999)}";
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            _hosting = true;
            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
            return GetStatus();
        }
    }

    public object StopHost()
    {
        lock (_gate)
        {
            _hosting = false;
            _connectedPeer = "";
            try { _cts?.Cancel(); } catch { }
            try { _cts?.Dispose(); } catch { }
            _cts = null;
            try { _listener?.Stop(); } catch { }
            _listener = null;
            return GetStatus();
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client), ct);
            }
            catch { break; }
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 3000;
                client.SendTimeout = 3000;
                using var stream = client.GetStream();
                byte[] buf = new byte[8192];
                int n = await stream.ReadAsync(buf);
                if (n <= 0) return;

                string raw = Encoding.UTF8.GetString(buf, 0, n);
                string firstLine = raw.Split("\r\n", 2)[0];
                string[] parts = firstLine.Split(' ');
                if (parts.Length < 2) return;
                string method = parts[0];
                string path = parts[1].Split('?')[0];

                if (path == "/frame.jpg")
                {
                    byte[] jpg = CaptureLiveFrameJpeg();
                    await WriteHttpAsync(stream, "200 OK", "image/jpeg", jpg, "Cache-Control: no-store\r\n");
                    return;
                }

                if (path == "/p2-input" && method == "POST")
                {
                    int bodyIdx = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    string body = bodyIdx >= 0 ? raw[(bodyIdx + 4)..] : "{}";
                    using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                    var r = doc.RootElement;
                    _connectedPeer = r.TryGetProperty("name", out var np) ? (np.GetString() ?? "Jogador 2") : "Jogador 2";
                    _lastPeerPing = DateTimeOffset.UtcNow;
                    ushort mask = r.TryGetProperty("mask", out var mp) ? (ushort)mp.GetInt32() : (ushort)0;
                    byte lx = r.TryGetProperty("lx", out var lxp) ? (byte)lxp.GetInt32() : (byte)128;
                    byte ly = r.TryGetProperty("ly", out var lyp) ? (byte)lyp.GetInt32() : (byte)128;
                    byte rx = r.TryGetProperty("rx", out var rxp) ? (byte)rxp.GetInt32() : (byte)128;
                    byte ry = r.TryGetProperty("ry", out var ryp) ? (byte)ryp.GetInt32() : (byte)128;
                    _onPlayer2Input?.Invoke(mask, lx, ly, rx, ry);
                    await WriteHttpAsync(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes("{\"ok\":true}"));
                    return;
                }

                byte[] html = Encoding.UTF8.GetBytes(BuildGuestClientHtml(_roomCode));
                await WriteHttpAsync(stream, "200 OK", "text/html; charset=utf-8", html);
            }
            catch { }
        }
    }

    private static async Task WriteHttpAsync(NetworkStream stream, string status, string contentType, byte[] body, string extraHeaders = "")
    {
        string hdr = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {body.Length}\r\n{extraHeaders}Connection: close\r\n\r\n";
        byte[] hdrBytes = Encoding.ASCII.GetBytes(hdr);
        await stream.WriteAsync(hdrBytes);
        if (body.Length > 0) await stream.WriteAsync(body);
        await stream.FlushAsync();
    }

    private byte[] CaptureLiveFrameJpeg()
    {
        lock (_jpegGate)
        {
            try
            {
                Rectangle? rect = _captureRectProvider();
                if (rect.HasValue && rect.Value.Width >= 64 && rect.Value.Height >= 64)
                {
                    using var src = new Bitmap(rect.Value.Width, rect.Value.Height, PixelFormat.Format24bppRgb);
                    using (var g = Graphics.FromImage(src))
                        g.CopyFromScreen(rect.Value.Location, Point.Empty, rect.Value.Size, CopyPixelOperation.SourceCopy);
                    using var scaled = new Bitmap(960, 540, PixelFormat.Format24bppRgb);
                    using (var g = Graphics.FromImage(scaled))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Low;
                        g.DrawImage(src, 0, 0, 960, 540);
                    }
                    using var ms = new MemoryStream(48 * 1024);
                    if (_jpegCodec != null) scaled.Save(ms, _jpegCodec, _jpegParams);
                    else scaled.Save(ms, ImageFormat.Jpeg);
                    return ms.ToArray();
                }

                // Clean PS5 waiting card when host is still in the menu (never return 0-byte broken image!)
                using var card = new Bitmap(960, 540, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(card))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new Rectangle(0, 0, 960, 540),
                        Color.FromArgb(10, 22, 48),
                        Color.FromArgb(4, 7, 16),
                        45f);
                    g.FillRectangle(bg, 0, 0, 960, 540);
                    using var f1 = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Point);
                    using var f2 = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Point);
                    using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString($"PCS5 NETPLAY CO-OP  •  {_roomCode}", f1, Brushes.White, new RectangleF(0, 175, 960, 70), sf);
                    using var cyan = new SolidBrush(Color.FromArgb(88, 196, 255));
                    g.DrawString("Sala conectada! Aguardando o Host iniciar um jogo PS2...", f2, cyan, new RectangleF(0, 250, 960, 45), sf);
                    using var muted = new SolidBrush(Color.FromArgb(160, 185, 215));
                    g.DrawString("Conecte seu controle Xbox / DualSense e pressione qualquer botão para entrar como Jogador 2.", f2, muted, new RectangleF(0, 300, 960, 40), sf);
                }
                using var msCard = new MemoryStream(32 * 1024);
                if (_jpegCodec != null) card.Save(msCard, _jpegCodec, _jpegParams);
                else card.Save(msCard, ImageFormat.Jpeg);
                return msCard.ToArray();
            }
            catch { return Array.Empty<byte>(); }
        }
    }

    private static List<string> GetLocalAndVpnIps()
    {
        var list = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;
                    // Prioritize Radmin VPN (26.x) / ZeroTier / LAN
                    if (ip.StartsWith("26.")) list.Insert(0, ip);
                    else list.Add(ip);
                }
            }
        }
        catch { }
        return list;
    }

    private static string BuildGuestClientHtml(string roomCode) => $@"<!DOCTYPE html>
<html lang=""pt-BR""><head><meta charset=""UTF-8""/><meta name=""viewport"" content=""width=device-width,initial-scale=1""/><title>PCS5 Netplay • {roomCode}</title>
<style>
*{{box-sizing:border-box;margin:0;padding:0}}
body{{background:#040710;color:#fff;font-family:'Segoe UI',system-ui,sans-serif;display:flex;flex-direction:column;height:100vh;overflow:hidden}}
.top{{display:flex;align-items:center;justify-content:space-between;padding:12px 24px;background:rgba(12,18,34,.92);border-bottom:1px solid rgba(255,255,255,.12);gap:14px}}
.brand{{display:flex;align-items:center;gap:12px;font-size:15px;font-weight:600}}
.pill{{padding:4px 12px;border-radius:999px;font-size:12px;background:rgba(88,196,255,.16);border:1px solid rgba(88,196,255,.45);color:#7dd3fc}}
.stage{{flex:1;display:flex;align-items:center;justify-content:center;padding:18px;background:radial-gradient(ellipse at 50% 40%,#0e1d3b,#040710 70%)}}
#v{{width:min(94vw,1120px);aspect-ratio:16/9;object-fit:contain;border-radius:16px;border:1px solid rgba(88,196,255,.35);background:#070b16;box-shadow:0 24px 64px rgba(0,0,0,.75)}}
button{{padding:7px 14px;border-radius:999px;border:1px solid rgba(255,255,255,.22);background:rgba(255,255,255,.08);color:#fff;font-size:12.5px;cursor:pointer}}
button:hover{{background:#fff;color:#050814}}
</style></head>
<body>
<div class=""top"">
  <div class=""brand""><span>🌐 PCS5 Netplay Co-op</span><span class=""pill"">{roomCode}</span></div>
  <div id=""st"" style=""font-size:13px;color:#cbd5e1;"">Conecte seu controle Xbox / PS5 e aperte qualquer botão (Jogador 2)</div>
  <button id=""fs"">⛶ Tela Cheia</button>
</div>
<div class=""stage""><img id=""v"" src=""/frame.jpg"" alt=""PCS5 Live Stream""/></div>
<script>
const img=document.getElementById('v'),st=document.getElementById('st');
document.getElementById('fs').onclick=()=>{{if(!document.fullscreenElement)document.documentElement.requestFullscreen().catch(()=>{{}});else document.exitFullscreen().catch(()=>{{}});}};
let busy=false;
function nextFrame(){{
  if(busy)return; busy=true;
  const loader=new Image();
  loader.onload=()=>{{img.src=loader.src;busy=false;setTimeout(nextFrame,55);}};
  loader.onerror=()=>{{busy=false;setTimeout(nextFrame,250);}};
  loader.src='/frame.jpg?t='+Date.now();
}}
nextFrame();
setInterval(()=>{{
  const pads=navigator.getGamepads?Array.from(navigator.getGamepads()).filter(Boolean):[];
  if(!pads.length)return;
  const p=pads[0]; let m=0; const b=(i)=>p.buttons[i]&&p.buttons[i].pressed;
  if(b(0))m|=1<<14;if(b(1))m|=1<<13;if(b(2))m|=1<<15;if(b(3))m|=1<<12;if(b(8))m|=1;if(b(9))m|=8;
  if(b(12))m|=16;if(b(13))m|=64;if(b(14))m|=128;if(b(15))m|=32;if(b(4))m|=1<<10;if(b(5))m|=1<<11;if(b(6))m|=1<<8;if(b(7))m|=1<<9;
  const ax=(v)=>Math.max(0,Math.min(255,Math.round((v+1)*127.5)));
  fetch('/p2-input',{{method:'POST',body:JSON.stringify({{name:'Jogador 2 ('+p.id.slice(0,18)+')',mask:m,lx:ax(p.axes[0]||0),ly:ax(p.axes[1]||0),rx:ax(p.axes[2]||0),ry:ax(p.axes[3]||0)}})}}).catch(()=>{{}});
  st.textContent='🎮 Jogador 2 conectado: '+p.id.slice(0,38);
}},45);
</script></body></html>";

    public void Dispose()
    {
        StopHost();
        try { _jpegParams.Dispose(); } catch { }
    }
}
