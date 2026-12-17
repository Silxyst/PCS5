// language: C#, file: windows-app-shell/NetplayService.cs, target: PCS5 Online Co-op / Local Netplay Host (30 FPS MJPEG Stream + Pad2 Bridge + Chat + PIN)
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PCS5;

public sealed class NetplayChatMessage
{
    public int Id { get; set; }
    public string Sender { get; set; } = "";
    public string Role { get; set; } = "system"; // host | guest | system
    public string Text { get; set; } = "";
    public string Time { get; set; } = "";
}

public sealed class NetplayNetworkEndpoint
{
    public string Ip { get; set; } = "";
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
    public int Priority { get; set; }
}

public sealed class NetplayService : IDisposable
{
    private static readonly JsonSerializerOptions JsonCamel = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly Func<Rectangle?> _captureRectProvider;
    private readonly Action<ushort, byte, byte, byte, byte>? _onPlayer2Input;
    private readonly Action? _onPeerDisconnected;
    private readonly object _gate = new();
    private readonly object _jpegGate = new();
    private readonly object _chatGate = new();
    private readonly object _frameGate = new();

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private volatile bool _hosting;
    private int _port = 5255;
    private string _roomCode = "";
    private string _roomPin = "";
    private string _hostName = "Host";
    private string _quality = "low"; // low (640x360) | medium (960x540) | high (1280x720)
    private volatile bool _streamVideo; // OFF by default — zero CPU/GPU screen-capture overhead!

    private string _connectedPeer = "";
    private string _peerController = "";
    private string _peerToken = "";
    private int _peerPingMs;
    private ushort _peerLastMask;
    private bool _peerWasConnected;
    private DateTimeOffset _lastPeerPing = DateTimeOffset.MinValue;
    private DateTimeOffset _lastViewerActivity = DateTimeOffset.MinValue;
    private readonly ConcurrentDictionary<string, byte> _kickedTokens = new();

    private readonly List<NetplayChatMessage> _chat = new();
    private int _nextChatId = 1;

    private readonly ImageCodecInfo? _jpegCodec;
    private byte[] _latestFrame = Array.Empty<byte>();
    private long _frameSeq;
    private int _streamFps;
    private Bitmap? _srcBmp;
    private Bitmap? _scaledBmp;
    private int _srcW, _srcH, _scaledW, _scaledH;

    public bool IsHosting => _hosting;

    public NetplayService(
        Func<Rectangle?> captureRectProvider,
        Action<ushort, byte, byte, byte, byte>? onPlayer2Input = null,
        Action? onPeerDisconnected = null)
    {
        _captureRectProvider = captureRectProvider;
        _onPlayer2Input = onPlayer2Input;
        _onPeerDisconnected = onPeerDisconnected;
        _jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
    }

    public object GetStatus()
    {
        bool peerActive = _hosting && (DateTimeOffset.UtcNow - _lastPeerPing).TotalSeconds < 6;
        var endpoints = GetLabeledNetworkIps(_port);
        string primaryUrl = _hosting
            ? (endpoints.FirstOrDefault()?.Url ?? $"http://127.0.0.1:{_port}/")
            : "";

        return new
        {
            hosting = _hosting,
            port = _port,
            roomCode = _roomCode,
            hasPin = !string.IsNullOrEmpty(_roomPin),
            quality = _quality,
            streamVideo = _streamVideo,
            streamFps = _hosting && _streamVideo ? _streamFps : 0,
            inviteUrl = primaryUrl,
            endpoints,
            ips = endpoints.Select(e => e.Ip).ToList(),
            peerConnected = peerActive,
            peerName = peerActive ? _connectedPeer : "",
            peerController = peerActive ? _peerController : "",
            peerPingMs = peerActive ? _peerPingMs : 0,
            peerMask = peerActive ? _peerLastMask : 0,
        };
    }

    public object StartHost(int port = 5255, string? pin = null, string? quality = null, string? hostName = null, bool streamVideo = false)
    {
        lock (_gate)
        {
            if (_hosting) return GetStatus();
            _port = Math.Clamp(port, 1024, 65000);
            _roomCode = $"PCS5-{Random.Shared.Next(1000, 9999)}";
            _roomPin = (pin ?? "").Trim();
            if (_roomPin.Length > 12) _roomPin = _roomPin[..12];
            if (!string.IsNullOrWhiteSpace(hostName)) _hostName = hostName.Trim();
            _streamVideo = streamVideo;
            SetQualityInternal(quality ?? _quality);

            _connectedPeer = "";
            _peerController = "";
            _peerToken = "";
            _peerPingMs = 0;
            _peerLastMask = 0;
            _peerWasConnected = false;
            _kickedTokens.Clear();
            _lastPeerPing = DateTimeOffset.MinValue;
            _lastViewerActivity = DateTimeOffset.UtcNow;

            lock (_chatGate)
            {
                _chat.Clear();
                _nextChatId = 1;
            }
            AddChatMessage("Sistema", "system", $"Sala {_roomCode} aberta! Aguardando Jogador 2...");

            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            _hosting = true;

            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
            _ = Task.Run(() => FrameProducerLoopAsync(_cts.Token));
            return GetStatus();
        }
    }

    public object StopHost()
    {
        lock (_gate)
        {
            bool wasHosting = _hosting;
            _hosting = false;
            _connectedPeer = "";
            _peerController = "";
            _peerToken = "";
            _peerPingMs = 0;
            _peerLastMask = 0;
            _peerWasConnected = false;
            _streamFps = 0;
            try { _cts?.Cancel(); } catch { }
            try { _cts?.Dispose(); } catch { }
            _cts = null;
            try { _listener?.Stop(); } catch { }
            _listener = null;
            DisposeBitmaps();
            if (wasHosting)
            {
                try { _onPeerDisconnected?.Invoke(); } catch { }
            }
            return GetStatus();
        }
    }

    public object SetQuality(string quality)
    {
        SetQualityInternal(quality);
        return new { ok = true, quality = _quality };
    }

    public object SetStreamVideo(bool enabled)
    {
        _streamVideo = enabled;
        if (!enabled)
        {
            _streamFps = 0;
            DisposeBitmaps();
        }
        return new { ok = true, streamVideo = _streamVideo };
    }

    private void SetQualityInternal(string? quality)
    {
        string q = (quality ?? "medium").Trim().ToLowerInvariant();
        _quality = q is "low" or "medium" or "high" ? q : "medium";
    }

    public object KickPeer()
    {
        string kickedName;
        lock (_gate)
        {
            kickedName = _connectedPeer;
            if (!string.IsNullOrEmpty(_peerToken))
                _kickedTokens[_peerToken] = 1;
            _connectedPeer = "";
            _peerController = "";
            _peerToken = "";
            _peerPingMs = 0;
            _peerLastMask = 0;
            _peerWasConnected = false;
            _lastPeerPing = DateTimeOffset.MinValue;
        }
        try { _onPeerDisconnected?.Invoke(); } catch { }
        if (!string.IsNullOrEmpty(kickedName))
            AddChatMessage("Sistema", "system", $"{kickedName} foi desconectado pelo Host.");
        return GetStatus();
    }

    public List<NetplayChatMessage> GetChatMessages(int sinceId = 0)
    {
        lock (_chatGate)
        {
            return _chat.Where(m => m.Id > sinceId).ToList();
        }
    }

    public NetplayChatMessage SendHostChat(string text, string? senderName = null)
    {
        string clean = (text ?? "").Trim();
        if (clean.Length > 240) clean = clean[..240];
        return AddChatMessage(string.IsNullOrWhiteSpace(senderName) ? _hostName : senderName.Trim(), "host", clean);
    }

    private NetplayChatMessage AddChatMessage(string sender, string role, string text)
    {
        var msg = new NetplayChatMessage
        {
            Id = Interlocked.Increment(ref _nextChatId),
            Sender = sender,
            Role = role,
            Text = text,
            Time = DateTime.Now.ToString("HH:mm"),
        };
        lock (_chatGate)
        {
            _chat.Add(msg);
            if (_chat.Count > 60) _chat.RemoveRange(0, _chat.Count - 60);
        }
        return msg;
    }

    private async Task FrameProducerLoopAsync(CancellationToken ct)
    {
        int framesThisSec = 0;
        var fpsSw = System.Diagnostics.Stopwatch.StartNew();

        while (!ct.IsCancellationRequested && _hosting)
        {
            var tickSw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // Release held Player 2 keys if peer timed out
                if (_peerWasConnected && (DateTimeOffset.UtcNow - _lastPeerPing).TotalSeconds > 4.5)
                {
                    string oldName = _connectedPeer;
                    _peerWasConnected = false;
                    _connectedPeer = "";
                    _peerController = "";
                    _peerLastMask = 0;
                    try { _onPeerDisconnected?.Invoke(); } catch { }
                    if (!string.IsNullOrEmpty(oldName))
                        AddChatMessage("Sistema", "system", $"{oldName} desconectou.");
                }

                // Only capture screen when explicitly opted-in by Host AND a viewer is active (0% CPU when OFF!)
                bool viewerActive = _streamVideo && (DateTimeOffset.UtcNow - _lastViewerActivity).TotalSeconds < 6.0;
                if (viewerActive)
                {
                    byte[] jpg = CaptureLiveFrameJpeg();
                    if (jpg.Length > 0)
                    {
                        lock (_frameGate)
                        {
                            _latestFrame = jpg;
                            _frameSeq++;
                        }
                        framesThisSec++;
                    }
                }
                else
                {
                    _streamFps = 0;
                }

                if (fpsSw.ElapsedMilliseconds >= 1000)
                {
                    _streamFps = _streamVideo ? framesThisSec : 0;
                    framesThisSec = 0;
                    fpsSw.Restart();
                }
            }
            catch { }

            int delayMs = _streamVideo
                ? Math.Max(15, 50 - (int)tickSw.ElapsedMilliseconds) // ~20 FPS smooth, low CPU when opted-in
                : 400; // idle watchdog when stream is OFF (0% CPU)
            try { await Task.Delay(delayMs, ct); } catch { break; }
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                client.NoDelay = true;
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch { break; }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 4000;
                client.SendTimeout = 5000;
                using var stream = client.GetStream();

                // Read HTTP headers (and optional small JSON body)
                byte[] buf = new byte[16384];
                int total = await stream.ReadAsync(buf.AsMemory(0, buf.Length), ct);
                if (total <= 0) return;

                string raw = Encoding.UTF8.GetString(buf, 0, total);
                int hdrEnd = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                string headerPart = hdrEnd >= 0 ? raw[..hdrEnd] : raw;
                string bodyPart = hdrEnd >= 0 ? raw[(hdrEnd + 4)..] : "";

                // If Content-Length indicates more bytes than already read, read the rest
                int contentLen = 0;
                foreach (var line in headerPart.Split("\r\n"))
                {
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        int.TryParse(line[15..].Trim(), out contentLen);
                }
                if (contentLen > 0 && contentLen <= 32768)
                {
                    int bodyBytesHave = Encoding.UTF8.GetByteCount(bodyPart);
                    while (bodyBytesHave < contentLen)
                    {
                        int r = await stream.ReadAsync(buf.AsMemory(0, Math.Min(buf.Length, contentLen - bodyBytesHave)), ct);
                        if (r <= 0) break;
                        bodyPart += Encoding.UTF8.GetString(buf, 0, r);
                        bodyBytesHave += r;
                    }
                }

                string firstLine = headerPart.Split("\r\n", 2)[0];
                string[] parts = firstLine.Split(' ');
                if (parts.Length < 2) return;
                string method = parts[0];
                string fullTarget = parts[1];
                int qIdx = fullTarget.IndexOf('?');
                string path = qIdx >= 0 ? fullTarget[..qIdx] : fullTarget;
                string query = qIdx >= 0 ? fullTarget[(qIdx + 1)..] : "";

                if (path == "/stream.mjpeg")
                {
                    await StreamMjpegAsync(stream, ct);
                    return;
                }

                if (path == "/frame.jpg")
                {
                    _lastViewerActivity = DateTimeOffset.UtcNow;
                    byte[] jpg;
                    lock (_frameGate) jpg = _latestFrame;
                    if (jpg.Length == 0) jpg = CaptureLiveFrameJpeg();
                    await WriteHttpAsync(stream, "200 OK", "image/jpeg", jpg, "Cache-Control: no-store\r\n");
                    return;
                }

                if (path == "/ping")
                {
                    _lastViewerActivity = DateTimeOffset.UtcNow;
                    var payload = JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        ok = true,
                        ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                        roomCode = _roomCode,
                        quality = _quality,
                        streamVideo = _streamVideo,
                        fps = _streamVideo ? _streamFps : 0,
                        hasPin = !string.IsNullOrEmpty(_roomPin),
                        gameRunning = _captureRectProvider().HasValue,
                    }, JsonCamel);
                    await WriteHttpAsync(stream, "200 OK", "application/json", payload, "Cache-Control: no-store\r\n");
                    return;
                }

                if (path == "/auth" && method == "POST")
                {
                    using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(bodyPart) ? "{}" : bodyPart);
                    var r = doc.RootElement;
                    string pin = r.TryGetProperty("pin", out var pp) ? (pp.GetString()?.Trim() ?? "") : "";
                    string name = r.TryGetProperty("name", out var np) ? (np.GetString()?.Trim() ?? "") : "";
                    if (string.IsNullOrWhiteSpace(name)) name = "Jogador 2";
                    if (name.Length > 28) name = name[..28];

                    if (!string.IsNullOrEmpty(_roomPin) && !string.Equals(pin, _roomPin, StringComparison.Ordinal))
                    {
                        var fail = JsonSerializer.SerializeToUtf8Bytes(new { ok = false, error = "PIN incorreto. Peça o código ao Host." });
                        await WriteHttpAsync(stream, "200 OK", "application/json", fail);
                        return;
                    }

                    string token = Guid.NewGuid().ToString("N")[..12];
                    _peerToken = token;
                    _connectedPeer = name;
                    _lastPeerPing = DateTimeOffset.UtcNow;
                    _lastViewerActivity = DateTimeOffset.UtcNow;
                    if (!_peerWasConnected)
                    {
                        _peerWasConnected = true;
                        AddChatMessage("Sistema", "system", $"🎮 {name} entrou na sala Co-op!");
                    }
                    var okResp = JsonSerializer.SerializeToUtf8Bytes(new { ok = true, token, name, roomCode = _roomCode, quality = _quality });
                    await WriteHttpAsync(stream, "200 OK", "application/json", okResp);
                    return;
                }

                if (path == "/p2-input" && method == "POST")
                {
                    using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(bodyPart) ? "{}" : bodyPart);
                    var r = doc.RootElement;
                    string token = r.TryGetProperty("token", out var tp) ? (tp.GetString() ?? "") : "";
                    if (!ValidatePeerToken(token))
                    {
                        var kicked = JsonSerializer.SerializeToUtf8Bytes(new { ok = false, kicked = true });
                        await WriteHttpAsync(stream, "200 OK", "application/json", kicked);
                        return;
                    }

                    string name = r.TryGetProperty("name", out var np) ? (np.GetString()?.Trim() ?? "") : "";
                    if (!string.IsNullOrWhiteSpace(name)) _connectedPeer = name.Length > 28 ? name[..28] : name;
                    if (string.IsNullOrWhiteSpace(_connectedPeer)) _connectedPeer = "Jogador 2";

                    if (r.TryGetProperty("pad", out var padP) && padP.ValueKind == JsonValueKind.String)
                        _peerController = padP.GetString() ?? "";
                    if (r.TryGetProperty("ping", out var pingP) && pingP.ValueKind == JsonValueKind.Number)
                        _peerPingMs = Math.Clamp(pingP.GetInt32(), 0, 9999);

                    _lastPeerPing = DateTimeOffset.UtcNow;
                    _lastViewerActivity = DateTimeOffset.UtcNow;
                    if (!_peerWasConnected)
                    {
                        _peerWasConnected = true;
                        AddChatMessage("Sistema", "system", $"🎮 {_connectedPeer} conectou o controle!");
                    }

                    ushort mask = r.TryGetProperty("mask", out var mp) ? (ushort)mp.GetInt32() : (ushort)0;
                    byte lx = r.TryGetProperty("lx", out var lxp) ? (byte)Math.Clamp(lxp.GetInt32(), 0, 255) : (byte)128;
                    byte ly = r.TryGetProperty("ly", out var lyp) ? (byte)Math.Clamp(lyp.GetInt32(), 0, 255) : (byte)128;
                    byte rx = r.TryGetProperty("rx", out var rxp) ? (byte)Math.Clamp(rxp.GetInt32(), 0, 255) : (byte)128;
                    byte ry = r.TryGetProperty("ry", out var ryp) ? (byte)Math.Clamp(ryp.GetInt32(), 0, 255) : (byte)128;
                    _peerLastMask = mask;

                    _onPlayer2Input?.Invoke(mask, lx, ly, rx, ry);
                    await WriteHttpAsync(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes("{\"ok\":true}"));
                    return;
                }

                if (path == "/chat" && method == "GET")
                {
                    int since = 0;
                    foreach (var kv in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (kv.StartsWith("since=", StringComparison.OrdinalIgnoreCase))
                            int.TryParse(kv[6..], out since);
                    }
                    var msgs = GetChatMessages(since);
                    var payload = JsonSerializer.SerializeToUtf8Bytes(new { ok = true, messages = msgs }, JsonCamel);
                    await WriteHttpAsync(stream, "200 OK", "application/json", payload, "Cache-Control: no-store\r\n");
                    return;
                }

                if (path == "/chat" && method == "POST")
                {
                    using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(bodyPart) ? "{}" : bodyPart);
                    var r = doc.RootElement;
                    string token = r.TryGetProperty("token", out var tp) ? (tp.GetString() ?? "") : "";
                    if (!ValidatePeerToken(token))
                    {
                        await WriteHttpAsync(stream, "403 Forbidden", "application/json", Encoding.UTF8.GetBytes("{\"ok\":false}"));
                        return;
                    }
                    string text = r.TryGetProperty("text", out var txp) ? (txp.GetString()?.Trim() ?? "") : "";
                    string sender = r.TryGetProperty("name", out var np) ? (np.GetString()?.Trim() ?? "") : _connectedPeer;
                    if (string.IsNullOrWhiteSpace(sender)) sender = "Jogador 2";
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (text.Length > 240) text = text[..240];
                        AddChatMessage(sender, "guest", text);
                    }
                    await WriteHttpAsync(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes("{\"ok\":true}"));
                    return;
                }

                if (path == "/quality" && method == "POST")
                {
                    using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(bodyPart) ? "{}" : bodyPart);
                    string q = doc.RootElement.TryGetProperty("quality", out var qp) ? (qp.GetString() ?? "medium") : "medium";
                    SetQualityInternal(q);
                    await WriteHttpAsync(stream, "200 OK", "application/json",
                        JsonSerializer.SerializeToUtf8Bytes(new { ok = true, quality = _quality }));
                    return;
                }

                byte[] html = Encoding.UTF8.GetBytes(BuildGuestClientHtml(_roomCode, !string.IsNullOrEmpty(_roomPin), _quality, _streamVideo));
                await WriteHttpAsync(stream, "200 OK", "text/html; charset=utf-8", html, "Cache-Control: no-store\r\n");
            }
            catch { }
        }
    }

    private bool ValidatePeerToken(string token)
    {
        if (!string.IsNullOrEmpty(token) && _kickedTokens.ContainsKey(token)) return false;
        if (!string.IsNullOrEmpty(_roomPin) && string.IsNullOrEmpty(token)) return false;
        if (!string.IsNullOrEmpty(_roomPin) && !string.IsNullOrEmpty(_peerToken) && token != _peerToken) return false;
        return true;
    }

    private async Task StreamMjpegAsync(NetworkStream stream, CancellationToken ct)
    {
        string hdr = "HTTP/1.1 200 OK\r\n" +
                     "Content-Type: multipart/x-mixed-replace; boundary=pcs5frame\r\n" +
                     "Cache-Control: no-store, no-cache, must-revalidate\r\n" +
                     "Pragma: no-cache\r\n" +
                     "Connection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(hdr), ct);
        await stream.FlushAsync(ct);

        long lastSentSeq = -1;
        while (!ct.IsCancellationRequested && _hosting)
        {
            _lastViewerActivity = DateTimeOffset.UtcNow;
            byte[] frame = Array.Empty<byte>();
            long seq;
            lock (_frameGate)
            {
                seq = _frameSeq;
                if (seq != lastSentSeq && _latestFrame.Length > 0)
                    frame = _latestFrame;
            }

            if (frame.Length > 0)
            {
                lastSentSeq = seq;
                string partHdr = $"--pcs5frame\r\nContent-Type: image/jpeg\r\nContent-Length: {frame.Length}\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(partHdr), ct);
                await stream.WriteAsync(frame, ct);
                await stream.WriteAsync(Encoding.ASCII.GetBytes("\r\n"), ct);
                await stream.FlushAsync(ct);
            }
            else
            {
                await Task.Delay(12, ct);
            }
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

    private (int W, int H, long Q) GetQualitySpec() => _quality switch
    {
        "low" => (640, 360, 52L),
        "high" => (1280, 720, 72L),
        _ => (960, 540, 64L),
    };

    private byte[] CaptureLiveFrameJpeg()
    {
        lock (_jpegGate)
        {
            try
            {
                var (targetW, targetH, jpegQ) = GetQualitySpec();
                using var ep = new EncoderParameters(1);
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, jpegQ);

                Rectangle? rect = _captureRectProvider();
                if (rect.HasValue && rect.Value.Width >= 64 && rect.Value.Height >= 64)
                {
                    var r = rect.Value;
                    if (_srcBmp == null || _srcW != r.Width || _srcH != r.Height)
                    {
                        _srcBmp?.Dispose();
                        _srcBmp = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
                        _srcW = r.Width;
                        _srcH = r.Height;
                    }
                    if (_scaledBmp == null || _scaledW != targetW || _scaledH != targetH)
                    {
                        _scaledBmp?.Dispose();
                        _scaledBmp = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb);
                        _scaledW = targetW;
                        _scaledH = targetH;
                    }

                    using (var gSrc = Graphics.FromImage(_srcBmp))
                        gSrc.CopyFromScreen(r.Location, Point.Empty, r.Size, CopyPixelOperation.SourceCopy);

                    using (var gOut = Graphics.FromImage(_scaledBmp))
                    {
                        gOut.InterpolationMode = InterpolationMode.Bilinear;
                        gOut.CompositingQuality = CompositingQuality.HighSpeed;
                        gOut.DrawImage(_srcBmp, 0, 0, targetW, targetH);
                    }

                    using var ms = new MemoryStream(64 * 1024);
                    if (_jpegCodec != null) _scaledBmp.Save(ms, _jpegCodec, ep);
                    else _scaledBmp.Save(ms, ImageFormat.Jpeg);
                    return ms.ToArray();
                }

                // Clean PS5 waiting card when host is still in the menu
                using var card = new Bitmap(960, 540, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(card))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using var bg = new LinearGradientBrush(
                        new Rectangle(0, 0, 960, 540),
                        Color.FromArgb(10, 22, 48),
                        Color.FromArgb(4, 7, 16),
                        45f);
                    g.FillRectangle(bg, 0, 0, 960, 540);
                    using var f1 = new Font("Segoe UI", 26f, FontStyle.Bold, GraphicsUnit.Point);
                    using var f2 = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Point);
                    using var f3 = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Point);
                    using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString($"PCS5 NETPLAY CO-OP  •  {_roomCode}", f1, Brushes.White, new RectangleF(0, 160, 960, 65), sf);
                    using var cyan = new SolidBrush(Color.FromArgb(88, 196, 255));
                    g.DrawString($"Conectado à sala de {_hostName} — aguardando o Host iniciar o jogo PS2...", f2, cyan, new RectangleF(0, 238, 960, 42), sf);
                    using var muted = new SolidBrush(Color.FromArgb(165, 190, 220));
                    g.DrawString("Jogador 2 pronto! Use controle Xbox / DualSense OU teclado (WASD + J/K/L/I + Enter).", f3, muted, new RectangleF(0, 292, 960, 38), sf);
                }
                using var msCard = new MemoryStream(32 * 1024);
                if (_jpegCodec != null) card.Save(msCard, _jpegCodec, ep);
                else card.Save(msCard, ImageFormat.Jpeg);
                return msCard.ToArray();
            }
            catch { return Array.Empty<byte>(); }
        }
    }

    private void DisposeBitmaps()
    {
        lock (_jpegGate)
        {
            try { _srcBmp?.Dispose(); } catch { }
            try { _scaledBmp?.Dispose(); } catch { }
            _srcBmp = null;
            _scaledBmp = null;
            _srcW = _srcH = _scaledW = _scaledH = 0;
        }
    }

    private static List<NetplayNetworkEndpoint> GetLabeledNetworkIps(int port)
    {
        var list = new List<NetplayNetworkEndpoint>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                string desc = $"{ni.Name} {ni.Description}".ToLowerInvariant();
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;

                    string label;
                    int prio;
                    if (ip.StartsWith("26.") || desc.Contains("radmin"))
                    {
                        label = "Radmin VPN (Internet)";
                        prio = 1;
                    }
                    else if (desc.Contains("tailscale") || ip.StartsWith("100."))
                    {
                        label = "Tailscale VPN (Internet)";
                        prio = 2;
                    }
                    else if (desc.Contains("zerotier"))
                    {
                        label = "ZeroTier VPN (Internet)";
                        prio = 3;
                    }
                    else if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                    {
                        label = "Rede Local (LAN / Wi-Fi)";
                        prio = 4;
                    }
                    else
                    {
                        label = ni.Name;
                        prio = 5;
                    }

                    list.Add(new NetplayNetworkEndpoint
                    {
                        Ip = ip,
                        Label = label,
                        Url = $"http://{ip}:{port}/",
                        Priority = prio,
                    });
                }
            }
        }
        catch { }

        return list
            .GroupBy(x => x.Ip)
            .Select(g => g.OrderBy(x => x.Priority).First())
            .OrderBy(x => x.Priority)
            .ToList();
    }

    private static string BuildGuestClientHtml(string roomCode, bool hasPin, string quality, bool streamVideo) => $@"<!DOCTYPE html>
<html lang=""pt-BR""><head><meta charset=""UTF-8""/><meta name=""viewport"" content=""width=device-width,initial-scale=1""/><title>PCS5 Netplay • {roomCode}</title>
<style>
*{{box-sizing:border-box;margin:0;padding:0}}
body{{background:#040710;color:#fff;font-family:'Segoe UI',system-ui,sans-serif;display:flex;flex-direction:column;height:100vh;overflow:hidden}}
.top{{display:flex;align-items:center;justify-content:space-between;padding:10px 20px;background:rgba(10,16,32,.95);border-bottom:1px solid rgba(255,255,255,.12);gap:12px;flex-wrap:wrap}}
.brand{{display:flex;align-items:center;gap:10px;font-size:15px;font-weight:700}}
.pill{{padding:4px 11px;border-radius:999px;font-size:12px;background:rgba(88,196,255,.16);border:1px solid rgba(88,196,255,.45);color:#7dd3fc;font-weight:600}}
.pill.ok{{background:rgba(52,211,153,.16);border-color:rgba(52,211,153,.45);color:#6ee7b7}}
.pill.warn{{background:rgba(251,191,36,.16);border-color:rgba(251,191,36,.45);color:#fde68a}}
.pill.bad{{background:rgba(248,113,113,.16);border-color:rgba(248,113,113,.45);color:#fca5a5}}
.controls{{display:flex;align-items:center;gap:8px}}
select,button,input{{font-family:inherit}}
.btn{{padding:6px 13px;border-radius:999px;border:1px solid rgba(255,255,255,.22);background:rgba(255,255,255,.08);color:#fff;font-size:12.5px;cursor:pointer;transition:.15s}}
.btn:hover{{background:#fff;color:#050814}}
.btn-primary{{background:#0070d1;border-color:#38bdf8;color:#fff;font-weight:600}}
.btn-primary:hover{{background:#0ea5e9;color:#fff}}
.sel{{padding:6px 10px;border-radius:999px;border:1px solid rgba(255,255,255,.22);background:#0d1528;color:#fff;font-size:12.5px;cursor:pointer}}
.main{{flex:1;display:flex;min-height:0;background:radial-gradient(ellipse at 45% 40%,#0e1d3b,#040710 72%)}}
.stage{{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:center;padding:14px;gap:10px;min-width:0}}
#v{{width:min(100%,1160px);max-height:calc(100vh - 128px);aspect-ratio:16/9;object-fit:contain;border-radius:14px;border:1px solid rgba(88,196,255,.35);background:#070b16;box-shadow:0 24px 64px rgba(0,0,0,.78)}}
.hud-bar{{display:flex;align-items:center;justify-content:space-between;width:min(100%,1160px);font-size:12.5px;color:#94a3b8;gap:10px;flex-wrap:wrap}}
.pad-pills{{display:flex;gap:5px;flex-wrap:wrap}}
.pad-key{{padding:2px 8px;border-radius:6px;background:rgba(255,255,255,.07);border:1px solid rgba(255,255,255,.12);font-size:11px;color:#94a3b8}}
.pad-key.on{{background:#38bdf8;border-color:#7dd3fc;color:#040710;font-weight:700}}
.chat{{width:300px;background:rgba(9,14,28,.96);border-left:1px solid rgba(255,255,255,.12);display:flex;flex-direction:column}}
.chat.hidden{{display:none}}
.chat-head{{padding:12px 14px;font-size:13px;font-weight:700;border-bottom:1px solid rgba(255,255,255,.1);display:flex;justify-content:space-between;align-items:center}}
.chat-list{{flex:1;overflow-y:auto;padding:12px;display:flex;flex-direction:column;gap:8px;font-size:13px}}
.msg{{padding:8px 10px;border-radius:10px;background:rgba(255,255,255,.06);line-height:1.35}}
.msg.host{{background:rgba(0,112,209,.22);border:1px solid rgba(56,189,248,.28)}}
.msg.sys{{background:transparent;color:#7dd3fc;font-size:12px;text-align:center;padding:4px}}
.msg b{{font-size:11.5px;color:#93c5fd;display:block;margin-bottom:2px}}
.chat-form{{display:flex;gap:6px;padding:10px;border-top:1px solid rgba(255,255,255,.1)}}
.chat-form input{{flex:1;padding:8px 10px;border-radius:8px;border:1px solid rgba(255,255,255,.18);background:#070c1a;color:#fff;font-size:13px}}
.join-overlay{{position:fixed;inset:0;background:rgba(4,7,16,.92);backdrop-filter:blur(12px);display:flex;align-items:center;justify-content:center;z-index:50}}
.join-overlay.hidden{{display:none}}
.join-card{{width:min(92vw,420px);background:#0d1528;border:1px solid rgba(88,196,255,.35);border-radius:18px;padding:24px;display:flex;flex-direction:column;gap:14px;box-shadow:0 24px 60px rgba(0,0,0,.7)}}
.join-card h2{{font-size:20px}}
.join-card p{{font-size:13px;color:#94a3b8;line-height:1.45}}
.join-card input{{width:100%;padding:10px 12px;border-radius:10px;border:1px solid rgba(255,255,255,.18);background:#070c1a;color:#fff;font-size:14px}}
.err{{color:#fca5a5;font-size:12.5px;min-height:16px}}
</style></head>
<body>
<div class=""join-overlay"" id=""join-ov"">
  <div class=""join-card"">
    <div style=""display:flex;align-items:center;justify-content:space-between;"">
      <h2>🌐 Entrar na Sala Co-op</h2>
      <span class=""pill"">{roomCode}</span>
    </div>
    <p>Você vai jogar como <b>Jogador 2</b> direto do navegador! Funciona com controle <b>Xbox / DualSense</b> ou <b>Teclado (WASD + J/K/L/I + Enter)</b>.</p>
    <input id=""j-name"" type=""text"" placeholder=""Seu apelido (ex: Jogador 2)"" maxlength=""28"" value=""Jogador 2""/>
    <input id=""j-pin"" type=""password"" placeholder=""PIN da sala"" maxlength=""12"" style=""display:{(hasPin ? "block" : "none")}""/>
    <div class=""err"" id=""j-err""></div>
    <button class=""btn btn-primary"" id=""j-go"" style=""padding:11px;font-size:14px;"">▶ Conectar como Jogador 2</button>
  </div>
</div>

<div class=""top"">
  <div class=""brand"">
    <span>🌐 PCS5 Co-op</span>
    <span class=""pill"">{roomCode}</span>
    <span class=""pill ok"" id=""ping-pill"">Ping: -- ms</span>
    <span class=""pill"" id=""fps-pill"">30 FPS</span>
  </div>
  <div class=""controls"">
    <select class=""sel"" id=""q-sel"" title=""Qualidade do Stream"">
      <option value=""low"" {(quality == "low" ? "selected" : "")}>360p (Rápido)</option>
      <option value=""medium"" {(quality == "medium" ? "selected" : "")}>540p (Equilibrado)</option>
      <option value=""high"" {(quality == "high" ? "selected" : "")}>720p (HD)</option>
    </select>
    <button class=""btn"" id=""toggle-chat"">💬 Chat</button>
    <button class=""btn"" id=""fs"">⛶ Tela Cheia</button>
  </div>
</div>

<div class=""main"">
  <div class=""stage"">
    <img id=""v"" alt=""PCS5 Live Stream"" style=""display:{(streamVideo ? "block" : "none")}""/>
    <div id=""no-vid-card"" style=""display:{(streamVideo ? "none" : "flex")};flex-direction:column;align-items:center;justify-content:center;gap:12px;width:min(100%,760px);padding:36px 28px;border-radius:18px;background:rgba(13,21,40,.92);border:1px solid rgba(88,196,255,.32);text-align:center;"">
      <div style=""font-size:36px;"">🎮</div>
      <h3 style=""font-size:20px;"">Modo Controle 2 — Zero Lag</h3>
      <p style=""font-size:13.5px;color:#94a3b8;max-width:520px;line-height:1.5;"">Seu controle está conectado direto ao emulador do Host com latência mínima (sem captura de tela pesada). Use controle Xbox/DualSense ou Teclado (<b>WASD + J/K/L/I + Q/E + Enter</b>).</p>
      <span class=""pill ok"">0% peso na GPU/CPU do Host</span>
    </div>
    <div class=""hud-bar"">
      <div id=""st"">🎮 Controle: conecte Xbox/PS5 ou use Teclado (WASD + J/K/L/I + Enter)</div>
      <div class=""pad-pills"" id=""pad-vis"">
        <span class=""pad-key"" data-b=""14"">✕</span>
        <span class=""pad-key"" data-b=""13"">○</span>
        <span class=""pad-key"" data-b=""15"">□</span>
        <span class=""pad-key"" data-b=""12"">△</span>
        <span class=""pad-key"" data-b=""10"">L1</span>
        <span class=""pad-key"" data-b=""11"">R1</span>
        <span class=""pad-key"" data-b=""3"">START</span>
      </div>
    </div>
  </div>
  <aside class=""chat"" id=""chat-pane"">
    <div class=""chat-head""><span>💬 Chat da Sala</span><span style=""font-size:11px;color:#7dd3fc;"">Ao vivo</span></div>
    <div class=""chat-list"" id=""chat-list""></div>
    <form class=""chat-form"" id=""chat-form"">
      <input id=""chat-in"" type=""text"" placeholder=""Mensagem para o Host..."" maxlength=""240"" autocomplete=""off""/>
      <button class=""btn btn-primary"" type=""submit"">Enviar</button>
    </form>
  </aside>
</div>

<script>
let token='', playerName='Jogador 2', lastChatId=0, pingMs=0, connected=false, videoOn={(streamVideo ? "true" : "false")};
const img=document.getElementById('v'), noVid=document.getElementById('no-vid-card'), st=document.getElementById('st');
const pingPill=document.getElementById('ping-pill'), fpsPill=document.getElementById('fps-pill');
const chatList=document.getElementById('chat-list'), chatIn=document.getElementById('chat-in');
const keyState={{}};

function startStream(){{
  if(!videoOn) {{ img.style.display='none'; if(noVid) noVid.style.display='flex'; return; }}
  if(noVid) noVid.style.display='none';
  img.style.display='block';
  img.src='/stream.mjpeg?t='+Date.now();
}}
img.onerror=()=>{{ if(connected && videoOn) setTimeout(startStream, 1500); }};

document.getElementById('fs').onclick=()=>{{
  if(!document.fullscreenElement) document.documentElement.requestFullscreen().catch(()=>{{}});
  else document.exitFullscreen().catch(()=>{{}});
}};
document.getElementById('toggle-chat').onclick=()=>{{
  document.getElementById('chat-pane').classList.toggle('hidden');
}};
document.getElementById('q-sel').onchange=async(e)=>{{
  await fetch('/quality',{{method:'POST',headers:{{'Content-Type':'application/json'}},body:JSON.stringify({{quality:e.target.value}})}}).catch(()=>{{}});
}};

async function doJoin(){{
  const name=(document.getElementById('j-name').value||'Jogador 2').trim();
  const pin=(document.getElementById('j-pin').value||'').trim();
  const err=document.getElementById('j-err');
  err.textContent='';
  try{{
    const res=await fetch('/auth',{{method:'POST',headers:{{'Content-Type':'application/json'}},body:JSON.stringify({{name,pin}})}});
    const data=await res.json();
    if(!data.ok){{ err.textContent=data.error||'Falha ao entrar.'; return; }}
    token=data.token||''; playerName=data.name||name; connected=true;
    document.getElementById('join-ov').classList.add('hidden');
    startStream();
  }}catch{{ err.textContent='Não foi possível conectar ao Host.'; }}
}}
document.getElementById('j-go').onclick=doJoin;
document.getElementById('j-pin').onkeydown=(e)=>{{ if(e.key==='Enter') doJoin(); }};
document.getElementById('j-name').onkeydown=(e)=>{{ if(e.key==='Enter') doJoin(); }};

// Keyboard fallback for Player 2 (disabled while typing in chat!)
window.addEventListener('keydown',(e)=>{{
  if(document.activeElement===chatIn || !connected) return;
  keyState[e.code]=true;
}});
window.addEventListener('keyup',(e)=>{{ keyState[e.code]=false; }});

function readKeyboardMask(){{
  let m=0, lx=128, ly=128;
  if(keyState['KeyW']||keyState['ArrowUp']){{ m|=16; ly=0; }}
  if(keyState['KeyS']||keyState['ArrowDown']){{ m|=64; ly=255; }}
  if(keyState['KeyA']||keyState['ArrowLeft']){{ m|=128; lx=0; }}
  if(keyState['KeyD']||keyState['ArrowRight']){{ m|=32; lx=255; }}
  if(keyState['KeyK']||keyState['Space']) m|=1<<14; // Cross
  if(keyState['KeyL']) m|=1<<13; // Circle
  if(keyState['KeyJ']) m|=1<<15; // Square
  if(keyState['KeyI']) m|=1<<12; // Triangle
  if(keyState['KeyQ']) m|=1<<10; // L1
  if(keyState['KeyE']) m|=1<<11; // R1
  if(keyState['Digit1']) m|=1<<8; // L2
  if(keyState['Digit3']) m|=1<<9; // R2
  if(keyState['Enter']) m|=8; // Start
  if(keyState['ShiftRight']||keyState['Backspace']) m|=1; // Select
  return {{m,lx,ly}};
}}

// Input loop (30 Hz) — Gamepad + Keyboard seamlessly merged!
setInterval(()=>{{
  if(!connected) return;
  const pads=navigator.getGamepads?Array.from(navigator.getGamepads()).filter(Boolean):[];
  const kb=readKeyboardMask();
  let m=kb.m, lx=kb.lx, ly=kb.ly, rx=128, ry=128, padName='Teclado (WASD+JKLI)';
  if(pads.length){{
    const p=pads[0]; const b=(i)=>p.buttons[i]&&p.buttons[i].pressed;
    if(b(0))m|=1<<14; if(b(1))m|=1<<13; if(b(2))m|=1<<15; if(b(3))m|=1<<12;
    if(b(8))m|=1; if(b(9))m|=8; if(b(10))m|=2; if(b(11))m|=4;
    if(b(12))m|=16; if(b(13))m|=64; if(b(14))m|=128; if(b(15))m|=32;
    if(b(4))m|=1<<10; if(b(5))m|=1<<11; if(b(6))m|=1<<8; if(b(7))m|=1<<9;
    const ax=(v)=>Math.max(0,Math.min(255,Math.round((v+1)*127.5)));
    if(Math.abs(p.axes[0]||0)>0.15 || Math.abs(p.axes[1]||0)>0.15){{ lx=ax(p.axes[0]||0); ly=ax(p.axes[1]||0); }}
    rx=ax(p.axes[2]||0); ry=ax(p.axes[3]||0);
    padName=p.id.slice(0,28);
  }}
  st.textContent='🎮 '+playerName+' • '+padName;
  document.querySelectorAll('#pad-vis .pad-key').forEach(el=>{{
    const bit=Number(el.dataset.b);
    el.classList.toggle('on', (m & (1<<bit)) !== 0);
  }});
  fetch('/p2-input',{{method:'POST',headers:{{'Content-Type':'application/json'}},body:JSON.stringify({{token,name:playerName,pad:padName,ping:pingMs,mask:m,lx,ly,rx,ry}})}})
    .then(r=>r.json())
    .then(d=>{{
      if(d && d.kicked){{
        connected=false;
        document.getElementById('join-ov').classList.remove('hidden');
        document.getElementById('j-err').textContent='Você foi desconectado pelo Host.';
      }}
    }}).catch(()=>{{}});
}},33);

// Ping & Chat poll (1.5s)
setInterval(async()=>{{
  if(!connected) return;
  const t0=performance.now();
  try{{
    const res=await fetch('/ping');
    const data=await res.json();
    pingMs=Math.round(performance.now()-t0);
    pingPill.textContent='Ping: '+pingMs+' ms';
    pingPill.className='pill '+(pingMs<60?'ok':(pingMs<130?'warn':'bad'));
    fpsPill.textContent=data.streamVideo ? ((data.fps||0)+' FPS') : 'Zero Lag';
    if(Boolean(data.streamVideo) !== videoOn){{
      videoOn = Boolean(data.streamVideo);
      startStream();
    }}
  }}catch{{}}
  try{{
    const cr=await fetch('/chat?since='+lastChatId);
    const cd=await cr.json();
    if(cd.ok && cd.messages && cd.messages.length){{
      for(const m of cd.messages){{
        const mid=Number(m.id ?? m.Id ?? 0);
        if(mid<=lastChatId) continue;
        lastChatId=mid;
        const role=m.role ?? m.Role ?? 'system';
        const sender=m.sender ?? m.Sender ?? '';
        const time=m.time ?? m.Time ?? '';
        const text=m.text ?? m.Text ?? '';
        const div=document.createElement('div');
        div.className='msg '+(role==='host'?'host':(role==='system'?'sys':''));
        if(role==='system') div.textContent=text;
        else {{
          const b=document.createElement('b'); b.textContent=sender+' • '+time;
          const s=document.createElement('span'); s.textContent=text;
          div.appendChild(b); div.appendChild(s);
        }}
        chatList.appendChild(div);
      }}
      chatList.scrollTop=chatList.scrollHeight;
    }}
  }}catch{{}}
}},1500);

document.getElementById('chat-form').onsubmit=async(e)=>{{
  e.preventDefault();
  const text=chatIn.value.trim();
  if(!text || !connected) return;
  chatIn.value='';
  await fetch('/chat',{{method:'POST',headers:{{'Content-Type':'application/json'}},body:JSON.stringify({{token,name:playerName,text}})}}).catch(()=>{{}});
}};
</script></body></html>";

    public void Dispose()
    {
        StopHost();
    }
}
