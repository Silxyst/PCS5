// language: C#, file: windows-app-shell/RemotePlayService.cs, target: PCS5 Remote Play LAN/Radmin Streaming & Discovery Server
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace PCS5;

public sealed class RemotePlayService : IDisposable
{
    public const int HttpPort = 5178;
    public const int DiscoveryUdpPort = 5179;

    private readonly Func<int> _localServerPortProvider;
    private readonly Func<Rectangle?> _captureRectProvider;
    private readonly Action<string, bool>? _onRemoteInput;
    private readonly System.Net.Http.HttpClient _proxyClient = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly ImageCodecInfo? _jpegCodec;

    private TcpListener? _tcpListener;
    private UdpClient? _udpDiscovery;
    private CancellationTokenSource? _cts;
    private volatile bool _running;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;

    public bool IsRunning => _running;

    public RemotePlayService(
        Func<int> localServerPortProvider,
        Func<Rectangle?> captureRectProvider,
        Action<string, bool>? onRemoteInput = null)
    {
        _localServerPortProvider = localServerPortProvider;
        _captureRectProvider = captureRectProvider;
        _onRemoteInput = onRemoteInput;
        _jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
    }

    public void Start()
    {
        if (_running) return;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            _tcpListener = new TcpListener(IPAddress.Any, HttpPort);
            _tcpListener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _tcpListener.Start(32);
            _running = true;
            _ = Task.Run(() => AcceptTcpLoopAsync(ct), ct);
        }
        catch
        {
            _running = false;
        }

        try
        {
            _udpDiscovery = new UdpClient(DiscoveryUdpPort);
            _udpDiscovery.EnableBroadcast = true;
            _ = Task.Run(() => DiscoveryLoopAsync(ct), ct);
        }
        catch
        {
            // UDP discovery is best-effort; manual IP always works
        }
    }

    public static List<string> GetLocalLanIps()
    {
        var list = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("169.254.") || ip == "127.0.0.1") continue;
                    if (!list.Contains(ip)) list.Add(ip);
                }
            }
        }
        catch { }
        return list;
    }

    private async Task DiscoveryLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _udpDiscovery != null)
        {
            try
            {
                var res = await _udpDiscovery.ReceiveAsync(ct);
                string msg = Encoding.UTF8.GetString(res.Buffer).Trim();
                if (!msg.StartsWith("PCS5_DISCOVER", StringComparison.OrdinalIgnoreCase)) continue;

                var payload = JsonSerializer.Serialize(new
                {
                    service = "PCS5_REMOTE_PLAY",
                    host = Environment.MachineName,
                    version = "2.0.1",
                    port = HttpPort,
                    ips = GetLocalLanIps()
                });
                byte[] reply = Encoding.UTF8.GetBytes(payload);
                await _udpDiscovery.SendAsync(reply, reply.Length, res.RemoteEndPoint);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch { }
        }
    }

    private async Task AcceptTcpLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _tcpListener != null)
        {
            try
            {
                var client = await _tcpListener.AcceptTcpClientAsync(ct);
                client.NoDelay = true;
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch { }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                stream.ReadTimeout = 10000;

                var headerBytes = new MemoryStream();
                var buf = new byte[1];
                int matched = 0;
                while (headerBytes.Length < 16384)
                {
                    int n = await stream.ReadAsync(buf, 0, 1, ct);
                    if (n <= 0) return;
                    headerBytes.WriteByte(buf[0]);
                    byte b = buf[0];
                    if ((matched == 0 && b == '\r') || (matched == 1 && b == '\n') ||
                        (matched == 2 && b == '\r') || (matched == 3 && b == '\n'))
                        matched++;
                    else
                        matched = b == '\r' ? 1 : 0;
                    if (matched == 4) break;
                }

                string headerText = Encoding.ASCII.GetString(headerBytes.ToArray());
                string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length == 0) return;

                string[] reqParts = lines[0].Split(' ');
                if (reqParts.Length < 2) return;
                string method = reqParts[0].ToUpperInvariant();
                string rawTarget = reqParts[1];
                string path = rawTarget;
                string query = "";
                int qIdx = rawTarget.IndexOf('?');
                if (qIdx >= 0)
                {
                    path = rawTarget[..qIdx];
                    query = rawTarget[(qIdx + 1)..];
                }

                int contentLength = 0;
                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(lines[i]["Content-Length:".Length..].Trim(), out contentLength);
                    }
                }

                byte[] bodyBytes = Array.Empty<byte>();
                if (contentLength > 0 && contentLength <= 2 * 1024 * 1024)
                {
                    bodyBytes = new byte[contentLength];
                    int readTotal = 0;
                    while (readTotal < contentLength)
                    {
                        int n = await stream.ReadAsync(bodyBytes, readTotal, contentLength - readTotal, ct);
                        if (n <= 0) break;
                        readTotal += n;
                    }
                }

                if (method == "OPTIONS")
                {
                    await WriteResponseAsync(stream, 204, "text/plain", Array.Empty<byte>(), ct);
                    return;
                }

                if (path == "/api/ping" && method == "GET")
                {
                    var json = JsonSerializer.Serialize(new
                    {
                        ok = true,
                        name = "PCS5 Remote Play",
                        host = Environment.MachineName,
                        version = "2.0.1",
                        port = HttpPort,
                        ips = GetLocalLanIps()
                    });
                    await WriteResponseAsync(stream, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), ct);
                    return;
                }

                if (path == "/stream" && method == "GET")
                {
                    await StreamMjpegAsync(stream, query, ct);
                    return;
                }

                if (path == "/api/input" && method == "POST")
                {
                    HandleRemoteInput(bodyBytes);
                    await WriteResponseAsync(stream, 200, "application/json", Encoding.UTF8.GetBytes("{\"ok\":true}"), ct);
                    return;
                }

                if (path == "/api/launch" && method == "POST")
                {
                    byte[] normalized = await NormalizeLaunchBodyAsync(bodyBytes, ct);
                    await ProxyToLocalServerAsync(stream, "POST", "/api/launch", normalized, ct);
                    return;
                }

                if (path == "/api/games" || path.StartsWith("/api/emu/", StringComparison.OrdinalIgnoreCase) ||
                    path == "/api/stop" || path.StartsWith("/covers/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("/api/cover", StringComparison.OrdinalIgnoreCase))
                {
                    string targetPath = path == "/api/stop" ? "/api/emu/stop" : rawTarget;
                    await ProxyToLocalServerAsync(stream, method, targetPath, bodyBytes, ct);
                    return;
                }

                await WriteResponseAsync(stream, 404, "application/json", Encoding.UTF8.GetBytes("{\"error\":\"not_found\"}"), ct);
            }
            catch { }
        }
    }

    private async Task ProxyToLocalServerAsync(NetworkStream outStream, string method, string targetPath, byte[] bodyBytes, CancellationToken ct)
    {
        try
        {
            int localPort = _localServerPortProvider();
            string url = $"http://127.0.0.1:{localPort}{targetPath}";
            using var req = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(method), url);
            if (bodyBytes.Length > 0)
            {
                req.Content = new System.Net.Http.ByteArrayContent(bodyBytes);
                req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            }
            using var res = await _proxyClient.SendAsync(req, ct);
            byte[] payload = await res.Content.ReadAsByteArrayAsync(ct);
            string contentType = res.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
            await WriteResponseAsync(outStream, (int)res.StatusCode, contentType, payload, ct);
        }
        catch (Exception ex)
        {
            var err = JsonSerializer.Serialize(new { ok = false, error = ex.Message });
            await WriteResponseAsync(outStream, 502, "application/json", Encoding.UTF8.GetBytes(err), ct);
        }
    }

    private async Task StreamMjpegAsync(NetworkStream stream, string query, CancellationToken ct)
    {
        int fps = ParseQueryInt(query, "fps", 30, 10, 60);
        int quality = ParseQueryInt(query, "q", 68, 30, 92);
        int maxWidth = ParseQueryInt(query, "w", 960, 480, 1920);
        int frameDelayMs = Math.Max(14, 1000 / fps);

        string header =
            "HTTP/1.1 200 OK\r\n" +
            "Access-Control-Allow-Origin: *\r\n" +
            "Cache-Control: no-cache, no-store, must-revalidate\r\n" +
            "Pragma: no-cache\r\n" +
            "Connection: close\r\n" +
            "Content-Type: multipart/x-mixed-replace; boundary=pcs5frame\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        await stream.WriteAsync(headerBytes, 0, headerBytes.Length, ct);

        using var encParams = new EncoderParameters(1);
        encParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
        using var frameMs = new MemoryStream(128 * 1024);

        var sw = new System.Diagnostics.Stopwatch();
        while (!ct.IsCancellationRequested)
        {
            sw.Restart();
            try
            {
                var rect = _captureRectProvider();
                Rectangle targetRect;
                if (rect.HasValue && rect.Value.Width >= 160 && rect.Value.Height >= 120)
                {
                    targetRect = rect.Value;
                }
                else
                {
                    var scr = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1280, 720);
                    targetRect = scr;
                }

                int dstW = targetRect.Width;
                int dstH = targetRect.Height;
                if (dstW > maxWidth)
                {
                    double scale = (double)maxWidth / dstW;
                    dstW = maxWidth;
                    dstH = Math.Max(120, (int)(dstH * scale));
                }

                using var srcBmp = new Bitmap(targetRect.Width, targetRect.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(srcBmp))
                {
                    g.CopyFromScreen(targetRect.Left, targetRect.Top, 0, 0, targetRect.Size, CopyPixelOperation.SourceCopy);
                }

                frameMs.SetLength(0);
                if (dstW != targetRect.Width || dstH != targetRect.Height)
                {
                    using var scaled = new Bitmap(dstW, dstH, PixelFormat.Format24bppRgb);
                    using (var sg = Graphics.FromImage(scaled))
                    {
                        sg.InterpolationMode = InterpolationMode.Bilinear;
                        sg.DrawImage(srcBmp, 0, 0, dstW, dstH);
                    }
                    if (_jpegCodec != null) scaled.Save(frameMs, _jpegCodec, encParams);
                    else scaled.Save(frameMs, ImageFormat.Jpeg);
                }
                else
                {
                    if (_jpegCodec != null) srcBmp.Save(frameMs, _jpegCodec, encParams);
                    else srcBmp.Save(frameMs, ImageFormat.Jpeg);
                }

                int len = (int)frameMs.Length;
                string partHeader =
                    $"--pcs5frame\r\nContent-Type: image/jpeg\r\nContent-Length: {len}\r\n\r\n";
                byte[] partBytes = Encoding.ASCII.GetBytes(partHeader);
                await stream.WriteAsync(partBytes, 0, partBytes.Length, ct);
                await stream.WriteAsync(frameMs.GetBuffer(), 0, len, ct);
                await stream.WriteAsync(new byte[] { (byte)'\r', (byte)'\n' }, 0, 2, ct);
            }
            catch
            {
                break;
            }

            int elapsed = (int)sw.ElapsedMilliseconds;
            int wait = frameDelayMs - elapsed;
            if (wait > 1)
            {
                try { await Task.Delay(wait, ct); } catch { break; }
            }
        }
    }

    private async Task<byte[]> NormalizeLaunchBodyAsync(byte[] bodyBytes, CancellationToken ct)
    {
        if (bodyBytes.Length == 0) return bodyBytes;
        try
        {
            using var doc = JsonDocument.Parse(bodyBytes);
            var root = doc.RootElement;
            string gamePath = root.TryGetProperty("gamePath", out var gp) ? (gp.GetString() ?? "") : "";
            if (string.IsNullOrWhiteSpace(gamePath) && root.TryGetProperty("path", out var p))
                gamePath = p.GetString() ?? "";
            string id = root.TryGetProperty("id", out var idP) ? (idP.GetString() ?? "") : "";
            string title = root.TryGetProperty("title", out var tP) ? (tP.GetString() ?? "") : "";
            string serial = root.TryGetProperty("serial", out var sP) ? (sP.GetString() ?? "") : "";
            string platform = root.TryGetProperty("platform", out var plP) ? (plP.GetString() ?? "") : "";

            // Resolve missing gamePath/title/serial/platform from local /api/games catalog
            if (string.IsNullOrWhiteSpace(gamePath) || string.IsNullOrWhiteSpace(title))
            {
                try
                {
                    int localPort = _localServerPortProvider();
                    string gamesJson = await _proxyClient.GetStringAsync($"http://127.0.0.1:{localPort}/api/games", ct);
                    using var gDoc = JsonDocument.Parse(gamesJson);
                    JsonElement arr = gDoc.RootElement.ValueKind == JsonValueKind.Array
                        ? gDoc.RootElement
                        : (gDoc.RootElement.TryGetProperty("games", out var gArr) ? gArr : default);
                    if (arr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in arr.EnumerateArray())
                        {
                            string itemId = item.TryGetProperty("id", out var ip) ? (ip.GetString() ?? "") : "";
                            string itemPath = item.TryGetProperty("path", out var pp) ? (pp.GetString() ?? "") :
                                              (item.TryGetProperty("gamePath", out var gpp) ? (gpp.GetString() ?? "") : "");
                            if ((!string.IsNullOrWhiteSpace(id) && string.Equals(itemId, id, StringComparison.OrdinalIgnoreCase)) ||
                                (!string.IsNullOrWhiteSpace(gamePath) && string.Equals(itemPath, gamePath, StringComparison.OrdinalIgnoreCase)))
                            {
                                if (string.IsNullOrWhiteSpace(gamePath)) gamePath = itemPath;
                                if (string.IsNullOrWhiteSpace(title) && item.TryGetProperty("title", out var tp2)) title = tp2.GetString() ?? "";
                                if (string.IsNullOrWhiteSpace(serial) && item.TryGetProperty("serial", out var sp2)) serial = sp2.GetString() ?? "";
                                if (string.IsNullOrWhiteSpace(platform) && item.TryGetProperty("platform", out var pl2)) platform = pl2.GetString() ?? "";
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            string payload = JsonSerializer.Serialize(new
            {
                mode = string.Equals(platform, "ps3", StringComparison.OrdinalIgnoreCase) ? "ps3" : "default",
                gamePath,
                title,
                serial,
                platform = string.IsNullOrWhiteSpace(platform) ? "ps2" : platform.ToLowerInvariant()
            });
            return Encoding.UTF8.GetBytes(payload);
        }
        catch
        {
            return bodyBytes;
        }
    }

    private void HandleRemoteInput(byte[] bodyBytes)
    {
        if (bodyBytes.Length == 0) return;
        try
        {
            using var doc = JsonDocument.Parse(bodyBytes);
            var root = doc.RootElement;
            string button = root.TryGetProperty("button", out var bProp) ? (bProp.GetString() ?? "") : "";
            bool pressed = root.TryGetProperty("pressed", out var pProp) && pProp.GetBoolean();
            if (string.IsNullOrWhiteSpace(button)) return;

            string btn = button.ToUpperInvariant();
            if (btn == "PS")
            {
                // Trigger PCS5 global RegisterHotKey(VK_F9) to toggle PS5 Quick Menu over PS2/PS3
                byte f9Scan = (byte)MapVirtualKey(0x78, 0);
                keybd_event(0x78, f9Scan, pressed ? 0u : KEYEVENTF_KEYUP, UIntPtr.Zero);
                return;
            }

            if (_onRemoteInput != null)
            {
                _onRemoteInput(btn, pressed);
                return;
            }

            byte vk = MapButtonToVk(button.ToUpperInvariant());
            if (vk == 0) return;

            byte scan = (byte)MapVirtualKey(vk, 0);
            uint flags = pressed ? 0u : KEYEVENTF_KEYUP;
            if (vk == 0x25 || vk == 0x26 || vk == 0x27 || vk == 0x28)
                flags |= KEYEVENTF_EXTENDEDKEY;
            keybd_event(vk, scan, flags, UIntPtr.Zero);
        }
        catch { }
    }

    private static byte MapButtonToVk(string button) => button switch
    {
        "UP" => 0x26,       // VK_UP
        "DOWN" => 0x28,     // VK_DOWN
        "LEFT" => 0x25,     // VK_LEFT
        "RIGHT" => 0x27,    // VK_RIGHT
        "CROSS" => 0x4B,    // 'K' (PS2/PS3 Cross)
        "CIRCLE" => 0x4C,   // 'L' (PS2/PS3 Circle)
        "SQUARE" => 0x4A,   // 'J' (PS2/PS3 Square)
        "TRIANGLE" => 0x49, // 'I' (PS2/PS3 Triangle)
        "L1" => 0x51,       // 'Q'
        "R1" => 0x45,       // 'E'
        "L2" => 0x31,       // '1'
        "R2" => 0x33,       // '3'
        "START" => 0x0D,    // VK_RETURN
        "SELECT" => 0x08,   // VK_BACK
        "PS" => 0x78,       // VK_F9 (PCS5 Quick Menu)
        _ => 0
    };

    private static int ParseQueryInt(string query, string key, int def, int min, int max)
    {
        if (string.IsNullOrEmpty(query)) return def;
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2 && kv[0].Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(kv[1], out int v)) return Math.Clamp(v, min, max);
            }
        }
        return def;
    }

    private static async Task WriteResponseAsync(NetworkStream stream, int statusCode, string contentType, byte[] body, CancellationToken ct)
    {
        string reason = statusCode switch
        {
            200 => "OK",
            204 => "No Content",
            404 => "Not Found",
            502 => "Bad Gateway",
            _ => "OK"
        };
        string header =
            $"HTTP/1.1 {statusCode} {reason}\r\n" +
            $"Access-Control-Allow-Origin: *\r\n" +
            $"Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
            $"Access-Control-Allow-Headers: Content-Type\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {body.Length}\r\n" +
            $"Connection: close\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        await stream.WriteAsync(headerBytes, 0, headerBytes.Length, ct);
        if (body.Length > 0)
            await stream.WriteAsync(body, 0, body.Length, ct);
    }

    public void Dispose()
    {
        _running = false;
        try { _cts?.Cancel(); } catch { }
        try { _cts?.Dispose(); } catch { }
        try { _tcpListener?.Stop(); } catch { }
        try { _udpDiscovery?.Close(); _udpDiscovery?.Dispose(); } catch { }
        try { _proxyClient.Dispose(); } catch { }
    }
}
