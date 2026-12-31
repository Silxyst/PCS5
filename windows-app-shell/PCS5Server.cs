// language: C#, file: windows-app-shell/PCS5Server.cs, target: PCS5 Native Emulator HTTP & Framebuffer Bridge
using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using PCS5.Core;
using PCS5.Core.Libretro;

namespace PCS5;

public sealed class PCS5Server : IDisposable
{
    private int _port;
    private readonly string _repoRoot;
    private readonly string _publicDir;
    private readonly Action? _requestExitForUpdate;
    private readonly PCS5Storage _storage;
    private readonly PS2System _native;
    private readonly Lrps2Engine _lrps2;
    private readonly Pcsx2Engine _pcsx2;
    private readonly Rpcs3Engine _rpcs3;
    private readonly DiscordRpcService _discord;
    private readonly TrophyPollerService _trophies;
    private readonly GameEnhancementsService _enhancements;
    private readonly ClipRecorderService _clipRecorder;
    private readonly CloudSyncService _cloudSync = new();
    private readonly NetplayService _netplay;
    private readonly RemotePlayService _remotePlay;
    private readonly SystemUpdateService _updater;
    private readonly ChdConverterService _chd;
    private readonly DualSenseLedService _dualsense = new();
    private IEmulatorEngine _active;
    private readonly object _engineGate = new();
    private string? _sessionGamePath;
    private DateTimeOffset _sessionStartedAt;
    private HttpListener _listener = new();
    private readonly System.Net.Http.HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;

    public string BaseUrl => $"http://127.0.0.1:{_port}";

    public PCS5Server(
        int port,
        string repoRoot,
        PS2System native,
        Lrps2Engine lrps2,
        Pcsx2Engine pcsx2,
        Func<System.Drawing.Rectangle?>? captureRectProvider = null,
        Action? onRequestExitForUpdate = null,
        string? justUpdatedVersion = null,
        Rpcs3Engine? rpcs3 = null)
    {
        _port = port;
        _repoRoot = repoRoot;
        _publicDir = Path.Combine(repoRoot, "web-ps5-ui", "public");
        _requestExitForUpdate = onRequestExitForUpdate;
        _storage = new PCS5Storage(repoRoot);
        _native = native;
        _lrps2 = lrps2;
        _pcsx2 = pcsx2;
        _rpcs3 = rpcs3 ?? new Rpcs3Engine(repoRoot);
        _active = _native;
        _updater = new SystemUpdateService(justUpdatedVersion);

        _discord = new DiscordRpcService();
        _trophies = new TrophyPollerService(_storage);
        _enhancements = new GameEnhancementsService(_pcsx2);
        _clipRecorder = new ClipRecorderService(captureRectProvider ?? (() => null));
        _remotePlay = new RemotePlayService(
            () => _port,
            captureRectProvider ?? (() => null),
            (button, pressed) =>
            {
                lock (_engineGate)
                {
                    if (_pcsx2.IsRunning)
                    {
                        _pcsx2.ApplyRemotePad1Button(button, pressed);
                        return;
                    }
                    if (_rpcs3.IsRunning)
                    {
                        _rpcs3.ApplyRemotePad1Button(button, pressed);
                        return;
                    }
                }
            });
        _chd = new ChdConverterService(repoRoot);
        _netplay = new NetplayService(
            captureRectProvider ?? (() => null),
            (mask, lx, ly, rx, ry) =>
            {
                lock (_engineGate)
                {
                    if (_pcsx2.IsRunning)
                        _pcsx2.ApplyRemotePad2State(mask, lx, ly, rx, ry);
                    else if (_active is Lrps2Engine le)
                        le.SetPadStateForPort(1, mask, lx, ly, rx, ry);
                }
            },
            () =>
            {
                lock (_engineGate)
                {
                    _pcsx2.ReleaseAllRemotePad2Keys();
                    if (_active is Lrps2Engine le) le.SetPadStateForPort(1, 0, 128, 128, 128, 128);
                }
            });

        _pcsx2.GameStopped += () =>
        {
            FlushSessionPlaytime();
            _discord.SetMenuPresence();
            try
            {
                var c = _storage.LoadConfig();
                if (c.CloudAutoSync && !string.IsNullOrWhiteSpace(c.CloudSyncDir))
                    _ = Task.Run(() => _cloudSync.SyncNow(c));
            }
            catch { }
        };

        _rpcs3.GameStopped += () =>
        {
            FlushSessionPlaytime();
            _discord.SetMenuPresence();
            try
            {
                var c = _storage.LoadConfig();
                if (c.CloudAutoSync && !string.IsNullOrWhiteSpace(c.CloudSyncDir))
                    _ = Task.Run(() => _cloudSync.SyncNow(c));
            }
            catch { }
        };

        var cfg = _storage.LoadConfig();
        ConfigureEngines(cfg);
        _discord.Enabled = cfg.DiscordRpcEnabled;
        _discord.ConfigureClientId(cfg.DiscordClientId);
        _clipRecorder.Enabled = cfg.ClipRecorderEnabled;
        _discord.SetMenuPresence();
        _trophies.Start();
        _clipRecorder.Start();
        _ = Task.Run(() => _dualsense.SetLightbarHex(cfg.Customization?.AccentColor));
    }

    public Task<object> SaveLast30SecondsClipAsync()
    {
        var cfg = _storage.LoadConfig();
        string serial;
        lock (_engineGate)
        {
            serial = _rpcs3.IsRunning && !string.IsNullOrEmpty(_rpcs3.ActiveTitleId)
                ? _rpcs3.ActiveTitleId
                : (string.IsNullOrEmpty(_active.ActiveSerial) ? "PCS5" : _active.ActiveSerial);
        }
        return _clipRecorder.SaveLast30SecondsClipAsync(cfg.VideosDir, serial);
    }

    private void ConfigureEngines(PCS5ConfigData cfg)
    {
        string cheatsDir = Path.Combine(_lrps2.SystemDir, "pcsx2", "cheats");
        _native.Configure(cfg.SavestatesDir, Math.Clamp(cfg.Upscale, 1, 4), cfg.FrameLimiter, cfg.SpeedMultiplier, cfg.Renderer);
        _lrps2.Configure(cfg.SavestatesDir, Math.Clamp(cfg.Upscale, 1, 4), cfg.FrameLimiter, cfg.SpeedMultiplier, cfg.Renderer);
        _lrps2.ConfigureAdvanced(cfg.Widescreen, cfg.NoInterlacing, cfg.FastBoot, cfg.Anisotropy, cfg.EmuVolume, cfg.Cheats, cfg.SharedMemoryCards);
        _pcsx2.ConfigureFromConfig(cfg, cheatsDir);
        _discord.Enabled = cfg.DiscordRpcEnabled;
        _discord.ConfigureClientId(cfg.DiscordClientId);
        _clipRecorder.Enabled = cfg.ClipRecorderEnabled;
        _pcsx2.RewindEnabled = cfg.RewindEnabled;
    }

    private bool IsLrps2BiosReady(PCS5ConfigData cfg)
    {
        string biosDir = Path.Combine(_lrps2.SystemDir, "pcsx2", "bios");
        if (Directory.Exists(biosDir) && Directory.EnumerateFiles(biosDir, "*.bin").Any())
            return true;

        // Also consider source BIOS available and ready to copy.
        if (!string.IsNullOrWhiteSpace(cfg.BiosFile))
        {
            string src = Path.Combine(cfg.BiosDir ?? "", cfg.BiosFile);
            if (File.Exists(src)) return true;
        }
        if (!string.IsNullOrWhiteSpace(cfg.BiosDir) && Directory.Exists(cfg.BiosDir))
        {
            return Directory.GetFiles(cfg.BiosDir, "*.bin", SearchOption.TopDirectoryOnly)
                .Any(f =>
                {
                    long len = new FileInfo(f).Length;
                    return len == 4 * 1024 * 1024 || len == 2 * 1024 * 1024;
                });
        }
        return false;
    }

    private (IEmulatorEngine? engine, string error) SelectEngine(string mode, string gamePath)
    {
        if (string.Equals(mode, "demo", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(gamePath, "builtin://pcs5-tech-demo", StringComparison.OrdinalIgnoreCase))
        {
            return (_native, "");
        }

        if (_pcsx2.IsAvailable)
            return (_pcsx2, "");

        if (_lrps2.IsAvailable)
            return (_lrps2, "");

        if (string.Equals(mode, "elf", StringComparison.OrdinalIgnoreCase) ||
            gamePath.EndsWith(".elf", StringComparison.OrdinalIgnoreCase))
        {
            return (_native, "");
        }

        return (null, "Motor LRPS2 não encontrado. Rode scripts/fetch-lrps2.ps1 para baixar pcsx2_libretro.dll.");
    }

    public void Start()
    {
        Exception? lastErr = null;
        for (int candidate = _port; candidate <= _port + 20; candidate++)
        {
            var listener = new HttpListener();
            try
            {
                listener.Prefixes.Add($"http://127.0.0.1:{candidate}/");
                listener.Start();
                _port = candidate;
                _listener = listener;
                _cts = new CancellationTokenSource();
                _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
                _remotePlay.Start();
                return;
            }
            catch (Exception ex)
            {
                lastErr = ex;
                try { listener.Close(); } catch { }
            }
        }
        throw new InvalidOperationException($"Não foi possível iniciar o servidor local do PCS5 nas portas {_port}–{_port + 20}: {lastErr?.Message}", lastErr);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener.IsListening)
        {
            try
            {
                var ctx = await _listener.GetContextAsync();
                _ = Task.Run(() => HandleContextAsync(ctx), ct);
            }
            catch (HttpListenerException) { break; }
            catch (ObjectDisposedException) { break; }
            catch { }
        }
    }

    private async Task HandleContextAsync(HttpListenerContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;
        string path = req.Url?.AbsolutePath ?? "/";

        try
        {
            if (path == "/api/emu/frame" && req.HttpMethod == "GET")
            {
                long seq = 0;
                int w, h; byte[] rgba;
                lock (_engineGate)
                {
                    if (_active is Lrps2Engine le)
                    {
                        seq = le.FrameSequence;
                        if (long.TryParse(req.QueryString["seq"], out long clientSeq) && clientSeq == seq && seq > 0)
                        {
                            res.StatusCode = 204;
                            res.Close();
                            return;
                        }
                    }
                    (w, h, rgba) = _active.SnapshotFramebuffer();
                }
                byte[] payload = new byte[8 + rgba.Length];
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(0, 4), w);
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4, 4), h);
                Buffer.BlockCopy(rgba, 0, payload, 8, rgba.Length);
                res.StatusCode = 200;
                if (seq > 0) res.Headers["X-Frame-Seq"] = seq.ToString();
                res.ContentType = "application/octet-stream";
                res.ContentLength64 = payload.Length;
                await res.OutputStream.WriteAsync(payload);
                res.Close();
                return;
            }

            if (path == "/api/emu/status" && req.HttpMethod == "GET")
            {
                if (_rpcs3.IsRunning)
                {
                    await SendJsonAsync(res, 200, _rpcs3.GetLiveTelemetry(_storage.LoadConfig()));
                    return;
                }
                TelemetrySnapshot snap;
                lock (_engineGate) { snap = _active.GetTelemetrySnapshot(); }
                await SendJsonAsync(res, 200, snap);
                return;
            }

            if (path == "/api/emu/debug-input" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    setPadCalls = Lrps2Engine.DebugSetPadCalls,
                    inputStateCalls = Lrps2Engine.DebugInputStateCalls,
                    inputStateJoypadCalls = Lrps2Engine.DebugInputStateJoypadCalls,
                    inputStateNonZero = Lrps2Engine.DebugInputStateNonZero,
                    lastInputInfo = Lrps2Engine.DebugLastInputInfo,
                    padMask = _active is Lrps2Engine le ? le.GetPadMaskForDebug() : -1,
                    tuples = Lrps2Engine.DebugInputTuples.OrderByDescending(kv => kv.Value)
                        .Take(40).ToDictionary(kv => kv.Key, kv => kv.Value),
                });
                return;
            }

            if (path == "/api/emu/input" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                int port = root.TryGetProperty("port", out var pProp) ? Math.Clamp(pProp.GetInt32(), 0, 1) : 0;
                ushort mask = root.TryGetProperty("buttons", out var bProp) ? (ushort)bProp.GetInt32() : (ushort)0;
                byte lx = root.TryGetProperty("lx", out var lxP) ? (byte)lxP.GetInt32() : (byte)128;
                byte ly = root.TryGetProperty("ly", out var lyP) ? (byte)lyP.GetInt32() : (byte)128;
                byte rx = root.TryGetProperty("rx", out var rxP) ? (byte)rxP.GetInt32() : (byte)128;
                byte ry = root.TryGetProperty("ry", out var ryP) ? (byte)ryP.GetInt32() : (byte)128;
                lock (_engineGate)
                {
                    if (_active is Lrps2Engine le) le.SetPadStateForPort(port, mask, lx, ly, rx, ry);
                    else if (port == 0) _active.SetPadState(mask, lx, ly, rx, ry);
                }
                await SendJsonAsync(res, 200, new { ok = true });
                return;
            }

            if (path == "/api/emu/pause" && req.HttpMethod == "POST") { lock (_engineGate) { if (_rpcs3.IsRunning) _rpcs3.SetPaused(true); else _active.Pause(); } await SendJsonAsync(res, 200, new { ok = true, paused = true }); return; }
            if (path == "/api/emu/resume" && req.HttpMethod == "POST") { lock (_engineGate) { if (_rpcs3.IsRunning) _rpcs3.SetPaused(false); else _active.Resume(); } await SendJsonAsync(res, 200, new { ok = true, paused = false }); return; }
            if (path == "/api/emu/reset" && req.HttpMethod == "POST") { lock (_engineGate) { if (_rpcs3.IsRunning) _rpcs3.Restart(_storage.LoadConfig()); else _active.Reset(); } await SendJsonAsync(res, 200, new { ok = true }); return; }
            if (path is "/api/emu/stop" or "/api/game/stop" && req.HttpMethod == "POST") { lock (_engineGate) { _active.Stop(); _rpcs3.Stop(); } FlushSessionPlaytime(); _discord.SetMenuPresence(); await SendJsonAsync(res, 200, new { ok = true }); return; }

            if (path == "/api/emu/live-visual" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                var cfg = _storage.LoadConfig();
                if (root.TryGetProperty("upscale", out var upP) && upP.ValueKind == JsonValueKind.Number)
                {
                    int scale = Math.Clamp(upP.GetInt32(), 1, 6);
                    cfg.Upscale = scale;
                    _storage.SaveConfig(cfg);
                    lock (_engineGate) { _pcsx2.ApplyLiveUpscale(scale); }
                }
                if (root.TryGetProperty("shader", out var shP) && shP.ValueKind == JsonValueKind.String)
                {
                    string shader = shP.GetString() ?? "none";
                    lock (_engineGate) { _pcsx2.ApplyLiveVisualFilter(shader); }
                }
                if (root.TryGetProperty("widescreen", out var wsP) && wsP.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    bool ws = wsP.GetBoolean();
                    cfg.Widescreen = ws;
                    _storage.SaveConfig(cfg);
                    lock (_engineGate) { _pcsx2.CycleLiveAspectRatio(ws); }
                }
                await SendJsonAsync(res, 200, new { ok = true, upscale = cfg.Upscale, widescreen = cfg.Widescreen });
                return;
            }

            if (path == "/api/profile" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                var games = _storage.ScanGames(cfg);
                var caps = _storage.ListCaptures(cfg);
                int savesCount = Directory.Exists(cfg.SavestatesDir)
                    ? Directory.GetFiles(cfg.SavestatesDir, "*.p2s").Length + Directory.GetFiles(cfg.SavestatesDir, "*.pcs5s").Length
                    : 0;
                int totalMinutes = cfg.PlayTimes.Values.Sum();
                string? topGamePath = cfg.PlayTimes.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault();
                var badges = new List<object>();
                badges.Add(new { id = "vulkan", icon = "⚡", label = "Mestre Vulkan", desc = "Motor gráfico Vulkan 1.3 ativo no PCS5" });
                if (games.Count >= 1) badges.Add(new { id = "collector", icon = "🎮", label = "Colecionador PS2", desc = $"{games.Count} título(s) na biblioteca" });
                if (!string.IsNullOrWhiteSpace(cfg.RaUsername)) badges.Add(new { id = "trophy", icon = "🏆", label = "Caçador de Troféus", desc = $"RetroAchievements: {cfg.RaUsername}" });
                if (caps.Items.Count >= 1) badges.Add(new { id = "creator", icon = "🎬", label = "Criador de Clipes", desc = $"{caps.Items.Count} captura(s) na Galeria" });
                if (savesCount >= 1) badges.Add(new { id = "saves", icon = "💾", label = "Veterano Save State", desc = $"{savesCount} estado(s) salvo(s)" });
                if (cfg.DiscordRpcEnabled) badges.Add(new { id = "discord", icon = "💬", label = "Discord Conectado", desc = "Rich Presence ativado no PCS5" });

                bool runningNow;
                string activeTitle;
                lock (_engineGate)
                {
                    runningNow = _active.IsRunning;
                    activeTitle = _active.ActiveTitle;
                }

                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    profile = cfg.Profile,
                    username = cfg.Username,
                    avatarImage = cfg.Customization.AvatarImage,
                    avatarGradient = cfg.Customization.AvatarGradient,
                    raUsername = cfg.RaUsername,
                    stats = new
                    {
                        totalMinutes,
                        gamesCount = games.Count,
                        favoritesCount = cfg.Favorites.Count,
                        capturesCount = caps.Items.Count,
                        savesCount,
                    },
                    runningNow,
                    activeTitle,
                    topGamePath,
                    recentGames = cfg.RecentGames,
                    badges,
                });
                return;
            }

            if (path == "/api/profile" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                var cfg = _storage.LoadConfig();
                if (root.TryGetProperty("displayName", out var dn))
                {
                    string name = dn.GetString()?.Trim() ?? "AN0N";
                    if (name.Length > 0) { cfg.Profile.DisplayName = name; cfg.Username = name; }
                }
                if (root.TryGetProperty("handle", out var hd)) cfg.Profile.Handle = hd.GetString() ?? cfg.Profile.Handle;
                if (root.TryGetProperty("tag", out var tg)) cfg.Profile.Tag = tg.GetString() ?? "#PCS5";
                if (root.TryGetProperty("pronouns", out var pr)) cfg.Profile.Pronouns = pr.GetString() ?? "";
                if (root.TryGetProperty("clanTag", out var ct)) cfg.Profile.ClanTag = ct.GetString() ?? "";
                if (root.TryGetProperty("clanIcon", out var ci)) cfg.Profile.ClanIcon = ci.GetString() ?? "💎";
                if (root.TryGetProperty("bio", out var bi)) cfg.Profile.Bio = bi.GetString() ?? "";
                if (root.TryGetProperty("privateNote", out var pn)) cfg.Profile.PrivateNote = pn.GetString() ?? "";
                if (root.TryGetProperty("statusMode", out var sm)) cfg.Profile.StatusMode = sm.GetString() ?? "online";
                if (root.TryGetProperty("customStatus", out var cs)) cfg.Profile.CustomStatus = cs.GetString() ?? "";
                if (root.TryGetProperty("bannerImage", out var bn)) cfg.Profile.BannerImage = bn.GetString() ?? "";
                if (root.TryGetProperty("bannerGradient", out var bg)) cfg.Profile.BannerGradient = bg.GetString() ?? cfg.Profile.BannerGradient;
                if (root.TryGetProperty("primaryColor", out var pc)) cfg.Profile.PrimaryColor = pc.GetString() ?? cfg.Profile.PrimaryColor;
                if (root.TryGetProperty("accentColor", out var ac)) cfg.Profile.AccentColor = ac.GetString() ?? cfg.Profile.AccentColor;
                if (root.TryGetProperty("avatarDecoration", out var ad)) cfg.Profile.AvatarDecoration = ad.GetString() ?? "none";
                if (root.TryGetProperty("nameStyle", out var ns)) cfg.Profile.NameStyle = ns.GetString() ?? "default";
                if (root.TryGetProperty("nameplate", out var np)) cfg.Profile.Nameplate = np.GetString() ?? "none";
                if (root.TryGetProperty("cardStyle", out var cst)) cfg.Profile.CardStyle = cst.GetString() ?? "glass";
                if (root.TryGetProperty("profileEffect", out var pe)) cfg.Profile.ProfileEffect = pe.GetString() ?? "none";
                if (root.TryGetProperty("customBadge", out var cb)) cfg.Profile.CustomBadge = cb.GetString() ?? "";
                if (root.TryGetProperty("socialLinks", out var sl) && sl.ValueKind == JsonValueKind.Array)
                {
                    var links = new List<ProfileLinkEntry>();
                    foreach (var el in sl.EnumerateArray())
                    {
                        if (el.ValueKind != JsonValueKind.Object) continue;
                        string lbl = el.TryGetProperty("label", out var lp) ? (lp.GetString()?.Trim() ?? "") : "";
                        string url = el.TryGetProperty("url", out var up) ? (up.GetString()?.Trim() ?? "") : "";
                        if (url.Length > 0 && (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
                        {
                            links.Add(new ProfileLinkEntry { Label = lbl.Length > 0 ? lbl : url, Url = url });
                            if (links.Count >= 4) break;
                        }
                    }
                    cfg.Profile.SocialLinks = links;
                }
                if (root.TryGetProperty("favoriteGameId", out var fg)) cfg.Profile.FavoriteGameId = fg.GetString() ?? "";
                if (root.TryGetProperty("favoriteGameNote", out var fn)) cfg.Profile.FavoriteGameNote = fn.GetString() ?? "";
                if (root.TryGetProperty("favoriteGameTags", out var ft) && ft.ValueKind == JsonValueKind.Array)
                    cfg.Profile.FavoriteGameTags = ft.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).Take(6).ToList();
                EnsureUsersInitialized(cfg);
                SaveActiveUserSnapshot(cfg);
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, profile = cfg.Profile });
                return;
            }

            if (path == "/api/emu/slowmo" && req.HttpMethod == "POST")
            {
                if (_rpcs3.IsRunning)
                {
                    await SendJsonAsync(res, 200, new { ok = true, slowMo = false, message = "Câmera Lenta é exclusiva do núcleo PS2." });
                    return;
                }
                using var doc = await ReadJsonDocAsync(req);
                bool nextSlow;
                lock (_engineGate)
                {
                    bool cur = _pcsx2.IsSlowMo;
                    nextSlow = doc.RootElement.TryGetProperty("enabled", out var enP) ? enP.GetBoolean() : !cur;
                    _pcsx2.SetSlowMotion(nextSlow);
                }
                await SendJsonAsync(res, 200, new { ok = true, slowMo = nextSlow });
                return;
            }

            if (path == "/api/emu/rewind" && req.HttpMethod == "POST")
            {
                if (_rpcs3.IsRunning)
                {
                    await SendJsonAsync(res, 200, new { ok = false, message = "Voltar 6s (Rewind) é exclusivo do núcleo PS2." });
                    return;
                }
                (bool ok, string message) rw;
                lock (_engineGate) { rw = _pcsx2.RewindLastSeconds(); }
                await SendJsonAsync(res, 200, new { ok = rw.ok, message = rw.message });
                return;
            }

            if (path == "/api/cloud/status" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    cloudSyncDir = cfg.CloudSyncDir,
                    cloudAutoSync = cfg.CloudAutoSync,
                    detectedFolders = CloudSyncService.DetectCloudFolders(),
                });
                return;
            }

            if (path == "/api/cloud/sync" && req.HttpMethod == "POST")
            {
                var cfg = _storage.LoadConfig();
                var syncRes = await Task.Run(() => _cloudSync.SyncNow(cfg));
                await SendJsonAsync(res, 200, syncRes);
                return;
            }

            if (path == "/api/online/local-2p" && req.HttpMethod == "GET")
            {
                object cfg2p;
                lock (_engineGate) cfg2p = _pcsx2.GetLocalMultiplayerConfig();
                await SendJsonAsync(res, 200, cfg2p);
                return;
            }

            if (path == "/api/online/local-2p" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                string p1 = r.TryGetProperty("pad1", out var p1P) ? (p1P.GetString() ?? "sdl0") : "sdl0";
                string p2 = r.TryGetProperty("pad2", out var p2P) ? (p2P.GetString() ?? "sdl1") : "sdl1";
                bool mt1 = r.TryGetProperty("multitapPort1", out var m1P) && m1P.GetBoolean();
                bool mt2 = r.TryGetProperty("multitapPort2", out var m2P) && m2P.GetBoolean();
                object saved;
                lock (_engineGate) saved = _pcsx2.ConfigureLocalMultiplayer(p1, p2, mt1, mt2);
                await SendJsonAsync(res, 200, saved);
                return;
            }

            if (path == "/api/online/dev9" && req.HttpMethod == "GET")
            {
                var allIni = _pcsx2.ReadAllIniSettings();
                allIni.TryGetValue("DEV9/Eth", out var eth);
                string G(string k, string def) => eth != null && eth.TryGetValue(k, out var v) ? v : def;

                bool npcapInstalled = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Npcap", "wpcap.dll"))
                    || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wpcap.dll"));

                var adapters = new List<object>();
                string radminIp = "";
                string radminDevice = "";
                try
                {
                    foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                        if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                        var ipv4 = ni.GetIPProperties().UnicastAddresses
                            .FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString() ?? "";
                        if (string.IsNullOrEmpty(ipv4) || ipv4.StartsWith("169.254.")) continue;
                        bool isRadmin = ipv4.StartsWith("26.") ||
                                        ni.Name.Contains("radmin", StringComparison.OrdinalIgnoreCase) ||
                                        ni.Description.Contains("radmin", StringComparison.OrdinalIgnoreCase);
                        if (isRadmin && string.IsNullOrEmpty(radminIp))
                        {
                            radminIp = ipv4;
                            radminDevice = ni.Description;
                        }
                        adapters.Add(new { name = ni.Name, description = ni.Description, ip = ipv4, isRadmin });
                    }
                }
                catch { }

                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    ethEnable = G("EthEnable", "false").Equals("true", StringComparison.OrdinalIgnoreCase),
                    ethApi = G("EthApi", npcapInstalled ? "PCAP Switched" : "Sockets"),
                    ethDevice = G("EthDevice", string.IsNullOrEmpty(radminDevice) ? "Auto" : radminDevice),
                    npcapInstalled,
                    radminDetected = !string.IsNullOrEmpty(radminIp),
                    radminIp,
                    radminDevice,
                    adapters,
                });
                return;
            }

            if (path == "/api/online/dev9" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                bool ethEnable = !r.TryGetProperty("ethEnable", out var eP) || eP.GetBoolean();
                string ethApi = r.TryGetProperty("ethApi", out var aP) ? (aP.GetString() ?? "Sockets") : "Sockets";
                if (ethApi is not ("Sockets" or "PCAP Switched" or "PCAP Bridged")) ethApi = "Sockets";
                string ethDevice = r.TryGetProperty("ethDevice", out var dP) ? (dP.GetString() ?? "Auto") : "Auto";
                string modeDns1 = r.TryGetProperty("modeDns1", out var m1P) ? (m1P.GetString() ?? "Manual") : "Manual";
                if (modeDns1 is not ("Auto" or "Manual" or "Internal")) modeDns1 = "Auto";
                string dns1 = r.TryGetProperty("dns1", out var dns1P) ? (dns1P.GetString()?.Trim() ?? "0.0.0.0") : "0.0.0.0";
                string dns2 = r.TryGetProperty("dns2", out var dns2P) ? (dns2P.GetString()?.Trim() ?? "8.8.8.8") : "8.8.8.8";
                bool interceptDhcp = r.TryGetProperty("interceptDhcp", out var dhP) ? dhP.GetBoolean() : (modeDns1 == "Manual");

                var batch = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["EthEnable"] = ethEnable ? "true" : "false",
                    ["EthApi"] = ethApi,
                    ["EthDevice"] = string.IsNullOrWhiteSpace(ethDevice) ? "Auto" : ethDevice,
                    ["InterceptDHCP"] = interceptDhcp ? "true" : "false",
                    ["AutoMask"] = "true",
                    ["AutoGateway"] = "true",
                    ["ModeDNS1"] = modeDns1,
                    ["DNS1"] = string.IsNullOrWhiteSpace(dns1) ? "0.0.0.0" : dns1,
                    ["ModeDNS2"] = modeDns1 == "Manual" && !string.IsNullOrWhiteSpace(dns2) && dns2 != "0.0.0.0" ? "Manual" : "Auto",
                    ["DNS2"] = string.IsNullOrWhiteSpace(dns2) ? "0.0.0.0" : dns2,
                };

                lock (_engineGate) _pcsx2.ApplyIniBatch("DEV9/Eth", batch);
                await SendJsonAsync(res, 200, new { ok = true, saved = batch });
                return;
            }

            if (path == "/api/online/test-dns" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string host = doc.RootElement.TryGetProperty("host", out var hP) ? (hP.GetString()?.Trim() ?? "") : "";
                if (string.IsNullOrWhiteSpace(host) || host == "0.0.0.0")
                {
                    await SendJsonAsync(res, 200, new { ok = true, reachable = true, pingMs = 0, message = "Modo LAN/Auto ativo (sem DNS externo)." });
                    return;
                }
                try
                {
                    using var ping = new System.Net.NetworkInformation.Ping();
                    var reply = await ping.SendPingAsync(host, 2500);
                    bool ok = reply.Status == System.Net.NetworkInformation.IPStatus.Success;
                    await SendJsonAsync(res, 200, new
                    {
                        ok = true,
                        reachable = ok,
                        pingMs = ok ? (int)reply.RoundtripTime : -1,
                        message = ok ? $"Servidor {host} online ({reply.RoundtripTime} ms)!" : $"Sem resposta ICMP de {host} ({reply.Status}) — servidor pode bloquear ping, mas DNS ainda funciona."
                    });
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, reachable = false, pingMs = -1, message = ex.Message });
                }
                return;
            }

            if (path == "/api/netplay/status" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _netplay.GetStatus());
                return;
            }

            if (path == "/api/netplay/host" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                int npPort = r.TryGetProperty("port", out var pP) && pP.ValueKind == JsonValueKind.Number ? pP.GetInt32() : 5255;
                string pin = r.TryGetProperty("pin", out var pinP) ? (pinP.GetString() ?? "") : "";
                string quality = r.TryGetProperty("quality", out var qP) ? (qP.GetString() ?? "low") : "low";
                bool streamVideo = r.TryGetProperty("streamVideo", out var svP) && svP.GetBoolean();
                var cfg = _storage.LoadConfig();
                string hostName = cfg.Profile?.DisplayName ?? "Host";
                lock (_engineGate) _pcsx2.SetNetplayPad2Mode(true);
                await SendJsonAsync(res, 200, _netplay.StartHost(npPort, pin, quality, hostName, streamVideo));
                return;
            }

            if (path == "/api/netplay/stream" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                bool enabled = doc.RootElement.TryGetProperty("enabled", out var eP) && eP.GetBoolean();
                await SendJsonAsync(res, 200, _netplay.SetStreamVideo(enabled));
                return;
            }

            if (path == "/api/netplay/stop" && req.HttpMethod == "POST")
            {
                lock (_engineGate) _pcsx2.SetNetplayPad2Mode(false);
                await SendJsonAsync(res, 200, _netplay.StopHost());
                return;
            }

            if (path == "/api/netplay/quality" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string quality = doc.RootElement.TryGetProperty("quality", out var qP) ? (qP.GetString() ?? "medium") : "medium";
                await SendJsonAsync(res, 200, _netplay.SetQuality(quality));
                return;
            }

            if (path == "/api/netplay/kick" && req.HttpMethod == "POST")
            {
                await SendJsonAsync(res, 200, _netplay.KickPeer());
                return;
            }

            if (path == "/api/netplay/chat" && req.HttpMethod == "GET")
            {
                int since = int.TryParse(req.QueryString["since"], out int s) ? s : 0;
                await SendJsonAsync(res, 200, new { ok = true, messages = _netplay.GetChatMessages(since) });
                return;
            }

            if (path == "/api/netplay/chat" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string text = doc.RootElement.TryGetProperty("text", out var txP) ? (txP.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                string hostName = cfg.Profile?.DisplayName ?? "Host";
                var msg = _netplay.SendHostChat(text, hostName);
                await SendJsonAsync(res, 200, new { ok = true, message = msg });
                return;
            }

            if (path == "/api/netplay/firewall" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                int npPort = doc.RootElement.TryGetProperty("port", out var pP) && pP.ValueKind == JsonValueKind.Number ? pP.GetInt32() : 5255;
                npPort = Math.Clamp(npPort, 1024, 65000);
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo("netsh",
                        $"advfirewall firewall add rule name=\"PCS5 Netplay Co-op ({npPort})\" dir=in action=allow protocol=TCP localport={npPort}")
                    {
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                    };
                    using var p = System.Diagnostics.Process.Start(psi);
                    if (p != null) await p.WaitForExitAsync();
                    bool ok = p != null && p.ExitCode == 0;
                    await SendJsonAsync(res, 200, new
                    {
                        ok,
                        port = npPort,
                        message = ok
                            ? $"Porta TCP {npPort} liberada no Firewall do Windows!"
                            : "Permissão negada ou cancelada pelo usuário."
                    });
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, port = npPort, message = ex.Message });
                }
                return;
            }

            if (path == "/api/game/trophies" && req.HttpMethod == "GET")
            {
                string serial = req.QueryString["serial"] ?? "PS2-DISC";
                string title = req.QueryString["title"] ?? serial;
                var cfg = _storage.LoadConfig();
                var trophyPayload = await BuildGameTrophiesAsync(cfg, serial, title);
                await SendJsonAsync(res, 200, trophyPayload);
                return;
            }

            if (path == "/api/store/homebrew" && req.HttpMethod == "GET")
            {
                var catalog = new List<object>
                {
                    new { id = "opl", title = "Open PS2 Loader (OPL)", author = "ps2homebrew", category = "Utilitário PS2", desc = "Loader open-source mais famoso do PlayStation 2 para gerenciar jogos, artes e configs.", repo = "ps2homebrew/Open-PS2-Loader", url = "https://github.com/ps2homebrew/Open-PS2-Loader/releases" },
                    new { id = "wlaunchelf", title = "wLaunchELF (uLaunchELF)", author = "ps2homebrew", category = "Gerenciador de Arquivos", desc = "Explorador de Memory Cards, HDD e executor de arquivos .ELF nativo do PS2.", repo = "ps2homebrew/wLaunchELF", url = "https://github.com/ps2homebrew/wLaunchELF/releases" },
                    new { id = "dungeon3d", title = "PS2 Homebrew 3D Demos & Dungeon", author = "glampert", category = "Jogo Homebrew 3D", desc = "Demos 3D em C++ e jogo Dungeon completo compilado em .ELF para PlayStation 2.", repo = "glampert/ps2-homebrew", url = "https://github.com/glampert/ps2-homebrew" },
                    new { id = "quake2ps2", title = "Quake II PS2 Port", author = "glampert", category = "Port FPS Open-Source", desc = "Port open-source de Quake II otimizado para o hardware Emotion Engine do PS2.", repo = "glampert/quake2-ps2", url = "https://github.com/glampert/quake2-ps2" },
                    new { id = "awesome-ps2", title = "Awesome PS2 Homebrew List", author = "terremoth", category = "Diretório Completo", desc = "Lista curada com dezenas de jogos homebrew, emuladores retrô e utilitários para PS2.", repo = "terremoth/awesome-ps2", url = "https://github.com/terremoth/awesome-ps2" },
                    new { id = "ps2sdk", title = "PS2DEV / PS2SDK", author = "ps2dev", category = "SDK & Ferramentas", desc = "Ecossistema oficial open-source para criar jogos e apps nativos de PlayStation 2.", repo = "ps2dev/ps2sdk", url = "https://github.com/ps2dev/ps2sdk" },
                };
                await SendJsonAsync(res, 200, new { ok = true, items = catalog });
                return;
            }

            if (path == "/api/store/install-homebrew" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string repo = doc.RootElement.TryGetProperty("repo", out var rp) ? (rp.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(repo) || !repo.Contains('/'))
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "Repositório inválido." });
                    return;
                }
                try
                {
                    using var reqMsg = new System.Net.Http.HttpRequestMessage(
                        System.Net.Http.HttpMethod.Get,
                        $"https://api.github.com/repos/{repo}/releases/latest");
                    reqMsg.Headers.UserAgent.ParseAdd("PCS5-Store/2.0");
                    using var resp = await _http.SendAsync(reqMsg);
                    if (!resp.IsSuccessStatusCode)
                    {
                        await SendJsonAsync(res, 200, new { ok = false, openBrowser = true, error = "Este projeto não possui binário .ELF direto na release — abrindo página no GitHub." });
                        return;
                    }
                    using var relDoc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                    string? elfUrl = null;
                    string? elfName = null;
                    if (relDoc.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var a in assets.EnumerateArray())
                        {
                            string n = a.TryGetProperty("name", out var np) ? (np.GetString() ?? "") : "";
                            string u = a.TryGetProperty("browser_download_url", out var up) ? (up.GetString() ?? "") : "";
                            if (n.EndsWith(".elf", StringComparison.OrdinalIgnoreCase))
                            {
                                elfName = n;
                                elfUrl = u;
                                break;
                            }
                        }
                    }
                    if (string.IsNullOrEmpty(elfUrl) || string.IsNullOrEmpty(elfName))
                    {
                        await SendJsonAsync(res, 200, new { ok = false, openBrowser = true, error = "Nenhum arquivo .ELF avulso na última release — abrindo GitHub Releases." });
                        return;
                    }
                    var cfg = _storage.LoadConfig();
                    string hbDir = Path.Combine(_storage.RepoRoot, "Games", "Homebrew");
                    Directory.CreateDirectory(hbDir);
                    string outFile = Path.Combine(hbDir, Path.GetFileName(elfName));
                    byte[] bytes = await _http.GetByteArrayAsync(elfUrl);
                    await File.WriteAllBytesAsync(outFile, bytes);
                    if (!cfg.IsoDirs.Any(d => string.Equals(Path.GetFullPath(d), Path.GetFullPath(Path.Combine(_storage.RepoRoot, "Games")), StringComparison.OrdinalIgnoreCase)))
                    {
                        cfg.IsoDirs.Add(Path.Combine(_storage.RepoRoot, "Games"));
                        _storage.SaveConfig(cfg);
                    }
                    await SendJsonAsync(res, 200, new { ok = true, fileName = elfName, path = outFile });
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = ex.Message });
                }
                return;
            }

            if (path == "/api/store/open-url" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string url = doc.RootElement.TryGetProperty("url", out var up) ? (up.GetString() ?? "") : "";
                if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    await SendJsonAsync(res, 200, new { ok = true });
                }
                else
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "URL inválida." });
                }
                return;
            }

            if (path == "/api/store/search-patches" && req.HttpMethod == "GET")
            {
                string q = (req.QueryString["q"] ?? "").Trim();
                var items = new List<object>();
                try
                {
                    var allPatches = await GetCachedPcsx2PatchesListAsync();
                    var matched = string.IsNullOrWhiteSpace(q) || q.Equals("60fps", StringComparison.OrdinalIgnoreCase)
                        ? allPatches.Take(18)
                        : allPatches.Where(p => p.name.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(18);
                    foreach (var p in matched)
                    {
                        items.Add(new
                        {
                            name = p.name,
                            serial = p.name.Split('_').FirstOrDefault()?.Replace(".pnach", "") ?? "PS2",
                            rawUrl = p.rawUrl,
                            htmlUrl = p.htmlUrl,
                            source = "PCSX2/pcsx2_patches (GitHub Oficial)",
                        });
                    }
                }
                catch { }
                await SendJsonAsync(res, 200, new { ok = true, query = q, items });
                return;
            }

            if (path == "/api/store/install-patch-url" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string rawUrl = doc.RootElement.TryGetProperty("rawUrl", out var rp) ? (rp.GetString() ?? "") : "";
                string fileName = doc.RootElement.TryGetProperty("name", out var np) ? (np.GetString() ?? "patch.pnach") : "patch.pnach";
                if (!rawUrl.StartsWith("https://raw.githubusercontent.com/PCSX2/", StringComparison.OrdinalIgnoreCase))
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "Fonte de patch não autorizada." });
                    return;
                }
                try
                {
                    string content = await _http.GetStringAsync(rawUrl);
                    string cheatsDir = _enhancements.GetCheatsDir();
                    Directory.CreateDirectory(cheatsDir);
                    string outPath = Path.Combine(cheatsDir, Path.GetFileName(fileName));
                    await File.WriteAllTextAsync(outPath, content, new UTF8Encoding(false));
                    _pcsx2.ApplyIniBatch("EmuCore", new Dictionary<string, string>
                    {
                        ["EnableCheats"] = "true",
                        ["EnableWideScreenPatches"] = "true",
                        ["EnableNoInterlacingPatches"] = "true",
                    });
                    await SendJsonAsync(res, 200, new { ok = true, path = outPath });
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = ex.Message });
                }
                return;
            }

            if (path == "/api/store/download-cover" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string serial = doc.RootElement.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "") : "";
                string style = doc.RootElement.TryGetProperty("style", out var stp) ? (stp.GetString() ?? "3d") : "3d";
                var cfg = _storage.LoadConfig();
                if (string.IsNullOrWhiteSpace(serial) || serial is "PS2-DISC" or "PCS5-DEMO")
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = "Serial PS2 inválido para capa automática." });
                    return;
                }
                Directory.CreateDirectory(cfg.CoversDir);
                string folder = style == "3d" ? "3d" : "default";
                string ext = style == "3d" ? ".png" : ".jpg";
                string url = $"https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/{folder}/{serial}{ext}";
                try
                {
                    using var resp = await _http.GetAsync(url);
                    if (!resp.IsSuccessStatusCode)
                    {
                        // Fallback to default jpg
                        url = $"https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/default/{serial}.jpg";
                        ext = ".jpg";
                        using var resp2 = await _http.GetAsync(url);
                        if (!resp2.IsSuccessStatusCode)
                        {
                            await SendJsonAsync(res, 200, new { ok = false, error = $"Capa não encontrada para {serial} no catálogo." });
                            return;
                        }
                        byte[] b2 = await resp2.Content.ReadAsByteArrayAsync();
                        string p2 = Path.Combine(cfg.CoversDir, $"{serial}{ext}");
                        await File.WriteAllBytesAsync(p2, b2);
                        await SendJsonAsync(res, 200, new { ok = true, path = p2, coverUrl = $"/api/cover?file={Uri.EscapeDataString(p2)}" });
                        return;
                    }
                    byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
                    // Remove alternate ext so FindCoverUrl picks the new one
                    string alt = Path.Combine(cfg.CoversDir, $"{serial}{(ext == ".png" ? ".jpg" : ".png")}");
                    if (File.Exists(alt)) try { File.Delete(alt); } catch { }
                    string outFile = Path.Combine(cfg.CoversDir, $"{serial}{ext}");
                    await File.WriteAllBytesAsync(outFile, bytes);
                    await SendJsonAsync(res, 200, new { ok = true, path = outFile, coverUrl = $"/api/cover?file={Uri.EscapeDataString(outFile)}" });
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = ex.Message });
                }
                return;
            }

            if (path == "/api/store/download-media" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string serial = doc.RootElement.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "") : "";
                string kind = doc.RootElement.TryGetProperty("kind", out var kp) ? (kp.GetString() ?? "audio") : "audio";
                string url = doc.RootElement.TryGetProperty("url", out var up) ? (up.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(serial) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = "Informe um jogo válido e uma URL direta (.mp3/.ogg/.mp4/.webm)." });
                    return;
                }
                try
                {
                    string mediaDir = Path.Combine(_storage.DataDir, "media", serial);
                    Directory.CreateDirectory(mediaDir);
                    string ext = Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant();
                    if (string.IsNullOrEmpty(ext)) ext = kind == "video" ? ".mp4" : ".mp3";
                    string outFile = Path.Combine(mediaDir, (kind == "video" ? "preview" : "theme") + ext);
                    using var resp = await _http.GetAsync(url);
                    resp.EnsureSuccessStatusCode();
                    byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
                    await File.WriteAllBytesAsync(outFile, bytes);
                    await SendJsonAsync(res, 200, new { ok = true, path = outFile });
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = ex.Message });
                }
                return;
            }

            if (path == "/api/users" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                EnsureUsersInitialized(cfg);
                SaveActiveUserSnapshot(cfg);
                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    activeUserId = cfg.ActiveUserId,
                    showOnBoot = cfg.ShowUserSelectOnBoot,
                    users = cfg.Users.Select(u => new
                    {
                        id = u.Id,
                        displayName = u.DisplayName,
                        handle = u.Profile?.Handle ?? "",
                        clanIcon = u.Profile?.ClanIcon ?? "💎",
                        clanTag = u.Profile?.ClanTag ?? "",
                        avatarImage = u.AvatarImage,
                        avatarGradient = u.AvatarGradient,
                        avatarDecoration = u.Profile?.AvatarDecoration ?? "ps5-ring",
                        nameStyle = u.Profile?.NameStyle ?? "default",
                        primaryColor = u.Profile?.PrimaryColor ?? "#111626",
                        accentColor = u.Profile?.AccentColor ?? "#58c4ff",
                        bannerImage = u.Profile?.BannerImage ?? "",
                        bannerGradient = u.Profile?.BannerGradient ?? "",
                        customStatus = u.Profile?.CustomStatus ?? "",
                        customBadge = u.Profile?.CustomBadge ?? "",
                        language = u.Settings?.HasSnapshot == true ? u.Settings.Language : cfg.Language,
                        upscale = u.Settings?.HasSnapshot == true ? u.Settings.Upscale : cfg.Upscale,
                        themePreset = u.Settings?.HasSnapshot == true ? (u.Settings.Customization?.Preset ?? "ps5-classic") : cfg.Customization.Preset,
                        memcardSlot1 = u.MemcardSlot1,
                        favoritesCount = u.Favorites.Count,
                        totalMinutes = u.PlayTimes.Values.Sum(),
                    }),
                });
                return;
            }

            if (path == "/api/users/create" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string name = doc.RootElement.TryGetProperty("displayName", out var np) ? (np.GetString()?.Trim() ?? "") : "";
                string themePreset = doc.RootElement.TryGetProperty("preset", out var prP) ? (prP.GetString()?.Trim() ?? "ps5-classic") : "ps5-classic";
                if (string.IsNullOrWhiteSpace(name)) name = $"Jogador {Random.Shared.Next(2, 99)}";
                var cfg = _storage.LoadConfig();
                EnsureUsersInitialized(cfg);
                SaveActiveUserSnapshot(cfg);
                string newId = "usr-" + Guid.NewGuid().ToString("N")[..8];
                string mcdName = $"Mcd-{newId}.ps2";
                await EnsureMemcardFileExistsAsync(cfg.MemcardsDir, mcdName);
                var palette = GetProfilePresetPalette(themePreset, cfg.Users.Count);
                var freshCust = new CustomizationConfig
                {
                    Preset = palette.preset,
                    AccentColor = palette.accent,
                    AvatarGradient = palette.grad,
                };
                var freshSettings = CaptureSettingsSnapshot(cfg);
                freshSettings.Customization = freshCust;
                freshSettings.ActivityCards = new List<ActivityCardEntry>();
                freshSettings.RaUsername = "";
                freshSettings.RaToken = "";
                freshSettings.RaApiKey = "";
                freshSettings.RaScore = 0;
                freshSettings.RaSoftcoreScore = 0;

                var user = new UserAccountEntry
                {
                    Id = newId,
                    DisplayName = name,
                    AvatarGradient = palette.grad,
                    MemcardSlot1 = mcdName,
                    Profile = new ProfileConfig
                    {
                        DisplayName = name,
                        Handle = name.ToLowerInvariant().Replace(' ', '.') + ".ps2",
                        PrimaryColor = palette.primary,
                        AccentColor = palette.accent,
                        BannerGradient = palette.grad,
                        AvatarDecoration = palette.deco,
                        NameStyle = palette.nameStyle,
                        ProfileEffect = palette.effect,
                    },
                    Settings = freshSettings,
                };
                cfg.Users.Add(user);
                if (cfg.Users.Count >= 2) cfg.ShowUserSelectOnBoot = true;
                ApplyUserToConfig(cfg, user);
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, activeUserId = cfg.ActiveUserId, user });
                return;
            }

            if (path == "/api/users/rename" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string targetId = doc.RootElement.TryGetProperty("userId", out var up) ? (up.GetString() ?? "") : "";
                string newName = doc.RootElement.TryGetProperty("displayName", out var np) ? (np.GetString()?.Trim() ?? "") : "";
                if (string.IsNullOrWhiteSpace(newName))
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = "Informe um nome válido." });
                    return;
                }
                var cfg = _storage.LoadConfig();
                EnsureUsersInitialized(cfg);
                var target = cfg.Users.FirstOrDefault(u => u.Id == targetId);
                if (target == null)
                {
                    await SendJsonAsync(res, 404, new { ok = false, error = "Perfil não encontrado." });
                    return;
                }
                target.DisplayName = newName;
                target.Profile.DisplayName = newName;
                if (target.Id == cfg.ActiveUserId)
                {
                    cfg.Username = newName;
                    cfg.Profile.DisplayName = newName;
                }
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, displayName = newName });
                return;
            }

            if (path == "/api/users/duplicate" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string sourceId = doc.RootElement.TryGetProperty("userId", out var up) ? (up.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                EnsureUsersInitialized(cfg);
                SaveActiveUserSnapshot(cfg);
                var src = cfg.Users.FirstOrDefault(u => u.Id == sourceId);
                if (src == null)
                {
                    await SendJsonAsync(res, 404, new { ok = false, error = "Perfil de origem não encontrado." });
                    return;
                }
                string newId = "usr-" + Guid.NewGuid().ToString("N")[..8];
                string mcdName = $"Mcd-{newId}.ps2";
                await EnsureMemcardFileExistsAsync(cfg.MemcardsDir, mcdName);

                var copy = CloneJson(src);
                copy.Id = newId;
                copy.DisplayName = $"{src.DisplayName} (Cópia)";
                copy.Profile.DisplayName = copy.DisplayName;
                copy.MemcardSlot1 = mcdName;
                copy.PlayTimes = new Dictionary<string, int>();
                copy.RecentGames = new List<RecentGameEntry>();
                cfg.Users.Add(copy);
                if (cfg.Users.Count >= 2) cfg.ShowUserSelectOnBoot = true;
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, userId = newId, displayName = copy.DisplayName });
                return;
            }

            if (path == "/api/users/switch" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string targetId = doc.RootElement.TryGetProperty("userId", out var up) ? (up.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                EnsureUsersInitialized(cfg);
                var target = cfg.Users.FirstOrDefault(u => u.Id == targetId);
                if (target == null)
                {
                    await SendJsonAsync(res, 404, new { ok = false, error = "Usuário não encontrado." });
                    return;
                }
                SaveActiveUserSnapshot(cfg);
                ApplyUserToConfig(cfg, target);
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, activeUserId = cfg.ActiveUserId, displayName = target.DisplayName, language = cfg.Language });
                return;
            }

            if (path == "/api/users/delete" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string targetId = doc.RootElement.TryGetProperty("userId", out var up) ? (up.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                EnsureUsersInitialized(cfg);
                if (cfg.Users.Count <= 1)
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = "Você precisa manter pelo menos 1 perfil no PCS5." });
                    return;
                }
                bool deletingActive = targetId == cfg.ActiveUserId;
                cfg.Users.RemoveAll(u => u.Id == targetId);
                if (deletingActive && cfg.Users.Count > 0)
                {
                    ApplyUserToConfig(cfg, cfg.Users[0]);
                }
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, activeUserId = cfg.ActiveUserId });
                return;
            }

            if (path == "/api/emu/turbo" && req.HttpMethod == "POST")
            {
                if (_rpcs3.IsRunning)
                {
                    await SendJsonAsync(res, 200, new { ok = true, turbo = false, message = "No PS3, altere o Limite de FPS em Configurações → PlayStation 3." });
                    return;
                }
                using var doc = await ReadJsonDocAsync(req);
                bool nextTurbo;
                lock (_engineGate)
                {
                    bool current = _active is Pcsx2Engine px0 ? px0.IsTurbo : (_active is Lrps2Engine le0 ? le0.IsTurbo : (_active is PS2System ps0 && ps0.IsTurbo));
                    nextTurbo = doc.RootElement.TryGetProperty("enabled", out var enP) ? enP.GetBoolean() : !current;
                    if (_active is Pcsx2Engine px) px.SetTurbo(nextTurbo);
                    else if (_active is Lrps2Engine le) le.SetTurbo(nextTurbo);
                    else if (_active is PS2System ps) ps.SetTurbo(nextTurbo);
                }
                await SendJsonAsync(res, 200, new { ok = true, turbo = nextTurbo });
                return;
            }

            if (path == "/api/cheats" && req.HttpMethod == "GET")
            {
                string cheatsDir = Path.Combine(_lrps2.SystemDir, "pcsx2", "cheats");
                Directory.CreateDirectory(cheatsDir);
                string serial = req.QueryString["serial"] ?? "";
                string safe = string.Concat(serial.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_'));
                string file = string.IsNullOrEmpty(safe) ? "" : Path.Combine(cheatsDir, $"{safe}.pnach");
                string content = (!string.IsNullOrEmpty(file) && File.Exists(file)) ? await File.ReadAllTextAsync(file) : "";
                var allFiles = Directory.GetFiles(cheatsDir, "*.pnach").Select(Path.GetFileName).ToArray();
                await SendJsonAsync(res, 200, new { ok = true, serial, cheatsDir, exists = !string.IsNullOrEmpty(file) && File.Exists(file), content, files = allFiles });
                return;
            }

            if (path == "/api/cheats" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string serial = doc.RootElement.TryGetProperty("serial", out var sP) ? (sP.GetString() ?? "") : "";
                string content = doc.RootElement.TryGetProperty("content", out var cP) ? (cP.GetString() ?? "") : "";
                string safe = string.Concat(serial.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_'));
                if (string.IsNullOrWhiteSpace(safe))
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "Serial inválido para arquivo .pnach." });
                    return;
                }
                string cheatsDir = Path.Combine(_lrps2.SystemDir, "pcsx2", "cheats");
                Directory.CreateDirectory(cheatsDir);
                string file = Path.Combine(cheatsDir, $"{safe}.pnach");
                if (string.IsNullOrWhiteSpace(content))
                {
                    if (File.Exists(file)) File.Delete(file);
                    await SendJsonAsync(res, 200, new { ok = true, deleted = true, path = file });
                    return;
                }
                await File.WriteAllTextAsync(file, content, new UTF8Encoding(false));
                await SendJsonAsync(res, 200, new { ok = true, path = file });
                return;
            }

            if (path == "/api/achievements/login" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                string user = root.TryGetProperty("username", out var up) ? (up.GetString()?.Trim() ?? "") : "";
                string pass = root.TryGetProperty("password", out var pp) ? (pp.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = "Informe seu usuário e senha do RetroAchievements." });
                    return;
                }
                try
                {
                    using var reqMsg = new System.Net.Http.HttpRequestMessage(
                        System.Net.Http.HttpMethod.Post,
                        "https://retroachievements.org/dorequest.php");
                    reqMsg.Headers.UserAgent.ParseAdd("PCS5/2.0 (PCSX2-Compatible; rcheevos)");
                    reqMsg.Content = new System.Net.Http.FormUrlEncodedContent(new Dictionary<string, string>
                    {
                        ["r"] = "login2",
                        ["u"] = user,
                        ["p"] = pass,
                    });
                    using var resp = await _http.SendAsync(reqMsg);
                    string body = await resp.Content.ReadAsStringAsync();
                    using var raDoc = JsonDocument.Parse(body);
                    var r = raDoc.RootElement;
                    bool success = r.TryGetProperty("Success", out var sp) && sp.ValueKind == JsonValueKind.True;
                    if (!success)
                    {
                        string err = r.TryGetProperty("Error", out var ep) ? (ep.GetString() ?? "Usuário ou senha inválidos.") : "Usuário ou senha inválidos.";
                        await SendJsonAsync(res, 200, new { ok = false, error = err });
                        return;
                    }

                    string canonicalUser = r.TryGetProperty("User", out var cu) ? (cu.GetString() ?? user) : user;
                    string token = r.TryGetProperty("Token", out var tk) ? (tk.GetString() ?? "") : "";
                    int score = r.TryGetProperty("Score", out var sc) && sc.ValueKind == JsonValueKind.Number ? sc.GetInt32() : 0;
                    int softScore = r.TryGetProperty("SoftcoreScore", out var ssc) && ssc.ValueKind == JsonValueKind.Number ? ssc.GetInt32() : 0;
                    long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                    // Write exact native PCSX2 [Achievements] credentials so rcheevos activates in-game automatically!
                    lock (_engineGate)
                    {
                        _pcsx2.ApplyIniBatch("Achievements", new Dictionary<string, string>
                        {
                            ["Enabled"] = "true",
                            ["Username"] = canonicalUser,
                            ["Token"] = token,
                            ["LoginTimestamp"] = ts.ToString(),
                            ["Notifications"] = "true",
                            ["SoundEffects"] = "true",
                            ["RichPresence"] = "true",
                            ["LeaderboardNotifications"] = "true",
                        });
                    }

                    var cfg = _storage.LoadConfig();
                    cfg.RaUsername = canonicalUser;
                    cfg.RaToken = token;
                    cfg.RaLoginTimestamp = ts;
                    cfg.RaScore = score;
                    cfg.RaSoftcoreScore = softScore;
                    _storage.SaveConfig(cfg);

                    await SendJsonAsync(res, 200, new
                    {
                        ok = true,
                        loggedIn = true,
                        username = canonicalUser,
                        score,
                        softcoreScore = softScore,
                        loginTimestamp = ts,
                        avatarUrl = $"https://media.retroachievements.org/UserPic/{Uri.EscapeDataString(canonicalUser)}.png",
                    });
                    return;
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, error = $"Falha ao conectar ao RetroAchievements: {ex.Message}" });
                    return;
                }
            }

            if (path == "/api/achievements/logout" && req.HttpMethod == "POST")
            {
                lock (_engineGate)
                {
                    _pcsx2.ApplyIniBatch("Achievements", new Dictionary<string, string>
                    {
                        ["Username"] = "",
                        ["Token"] = "",
                        ["LoginTimestamp"] = "0",
                    });
                }
                var cfg = _storage.LoadConfig();
                cfg.RaUsername = "";
                cfg.RaToken = "";
                cfg.RaLoginTimestamp = 0;
                cfg.RaScore = 0;
                cfg.RaSoftcoreScore = 0;
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, loggedIn = false });
                return;
            }

            if (path == "/api/achievements/status" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                Dictionary<string, Dictionary<string, string>> ini;
                lock (_engineGate) { ini = _pcsx2.ReadAllIniSettings(); }
                ini.TryGetValue("Achievements", out var achSec);
                string iniUser = achSec != null && achSec.TryGetValue("Username", out var u) ? u : "";
                string iniToken = achSec != null && achSec.TryGetValue("Token", out var t) ? t : "";
                string activeUser = !string.IsNullOrWhiteSpace(iniUser) ? iniUser : cfg.RaUsername;
                bool loggedIn = !string.IsNullOrWhiteSpace(activeUser) && (!string.IsNullOrWhiteSpace(iniToken) || !string.IsNullOrWhiteSpace(cfg.RaToken));
                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    loggedIn,
                    username = activeUser,
                    score = cfg.RaScore,
                    softcoreScore = cfg.RaSoftcoreScore,
                    loginTimestamp = cfg.RaLoginTimestamp,
                    hasApiKey = !string.IsNullOrWhiteSpace(cfg.RaApiKey),
                    avatarUrl = string.IsNullOrWhiteSpace(activeUser) ? "" : $"https://media.retroachievements.org/UserPic/{Uri.EscapeDataString(activeUser)}.png",
                });
                return;
            }

            if (path == "/api/achievements/summary" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                if (string.IsNullOrWhiteSpace(cfg.RaUsername) || string.IsNullOrWhiteSpace(cfg.RaApiKey))
                {
                    await SendJsonAsync(res, 200, new { ok = true, configured = false, username = cfg.Username, points = 0, softcorePoints = 0, rank = (int?)null, recent = Array.Empty<object>() });
                    return;
                }
                try
                {
                    string url = $"https://retroachievements.org/API/API_GetUserSummary.php?u={Uri.EscapeDataString(cfg.RaUsername)}&y={Uri.EscapeDataString(cfg.RaApiKey)}&g=5&a=5";
                    using var resp = await _http.GetAsync(url);
                    if (!resp.IsSuccessStatusCode)
                    {
                        await SendJsonAsync(res, 200, new { ok = false, configured = true, error = $"RetroAchievements HTTP {(int)resp.StatusCode}" });
                        return;
                    }
                    string raJson = await resp.Content.ReadAsStringAsync();
                    using var raDoc = JsonDocument.Parse(raJson);
                    var r = raDoc.RootElement;
                    int pts = r.TryGetProperty("TotalPoints", out var tp) && tp.ValueKind == JsonValueKind.Number ? tp.GetInt32() : 0;
                    int softPts = r.TryGetProperty("TotalSoftcorePoints", out var sp) && sp.ValueKind == JsonValueKind.Number ? sp.GetInt32() : 0;
                    string? rankStr = r.TryGetProperty("Rank", out var rk) ? rk.ToString() : null;
                    string? status = r.TryGetProperty("Status", out var stP) ? stP.GetString() : "Offline";
                    await SendJsonAsync(res, 200, new { ok = true, configured = true, username = cfg.RaUsername, points = pts, softcorePoints = softPts, rank = rankStr, status });
                    return;
                }
                catch (Exception ex)
                {
                    await SendJsonAsync(res, 200, new { ok = false, configured = true, error = ex.Message });
                    return;
                }
            }

            if (path == "/api/trophies/poll" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                var items = cfg.TrophyPopupsEnabled ? _trophies.DrainPending() : new List<TrophyNotification>();
                if (items.Count > 0) _dualsense.FlashTrophyGold();
                await SendJsonAsync(res, 200, new { ok = true, items });
                return;
            }

            // =========================================================================
            // 1. System Software Auto-Updater (GitHub Releases + Console Auto-Apply)
            // =========================================================================
            if (path == "/api/system/check-update" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                string? customRepo = req.QueryString["repo"];
                bool autoMode = req.QueryString["auto"] == "1";
                bool autoDl = req.QueryString["autoDownload"] == "1" || (autoMode && cfg.AutoUpdateDownload);
                await SendJsonAsync(res, 200, await _updater.CheckForUpdateAsync(
                    string.IsNullOrWhiteSpace(customRepo) ? cfg.UpdateRepo : customRepo,
                    autoDownload: autoDl));
                return;
            }

            if (path == "/api/system/update-status" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _updater.GetDownloadStatus());
                return;
            }

            if (path == "/api/system/download-update" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string url = doc.RootElement.TryGetProperty("downloadUrl", out var up) ? (up.GetString() ?? "") : "";
                bool autoApply = doc.RootElement.TryGetProperty("autoApply", out var ap) && ap.GetBoolean();
                await SendJsonAsync(res, 200, _updater.StartBackgroundDownload(url, autoApply, _repoRoot, _requestExitForUpdate));
                return;
            }

            if (path == "/api/system/cancel-update" && req.HttpMethod == "POST")
            {
                await SendJsonAsync(res, 200, _updater.CancelDownload());
                return;
            }

            if (path == "/api/system/apply-update" && req.HttpMethod == "POST")
            {
                await SendJsonAsync(res, 200, _updater.ApplyUpdateAndRestart(_repoRoot, _requestExitForUpdate));
                return;
            }

            if (path == "/api/system/install-update" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string url = doc.RootElement.TryGetProperty("downloadUrl", out var up) ? (up.GetString() ?? "") : "";
                await SendJsonAsync(res, 200, _updater.StartBackgroundDownload(url, autoApply: true, _repoRoot, _requestExitForUpdate));
                return;
            }

            if (path == "/api/system/dismiss-just-updated" && req.HttpMethod == "POST")
            {
                _updater.DismissJustUpdated();
                await SendJsonAsync(res, 200, new { ok = true });
                return;
            }

            // =========================================================================
            // 2. Built-in ISO -> CHD Compressor
            // =========================================================================
            if (path == "/api/tools/chd/status" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _chd.GetStatus());
                return;
            }

            if (path == "/api/tools/chd/convert" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                string isoPath = r.TryGetProperty("isoPath", out var ip) ? (ip.GetString() ?? "") : "";
                bool delOrig = r.TryGetProperty("deleteOriginal", out var dp) && dp.ValueKind == JsonValueKind.True;
                await SendJsonAsync(res, 200, await _chd.ConvertIsoToChdAsync(isoPath, delOrig));
                return;
            }

            // =========================================================================
            // 3. Real PS2 Memory Card Visual Browser & Backup
            // =========================================================================
            if (path == "/api/memcards/inspect" && req.HttpMethod == "GET")
            {
                string file = req.QueryString["file"] ?? "";
                if (!Path.IsPathRooted(file))
                {
                    var cfg = _storage.LoadConfig();
                    file = Path.Combine(cfg.MemcardsDir, Path.GetFileName(file));
                }
                await SendJsonAsync(res, 200, Ps2MemcardInspector.InspectMemoryCard(file));
                return;
            }

            if (path == "/api/memcards/backup" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string name = doc.RootElement.TryGetProperty("name", out var np) ? (np.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                string src = Path.Combine(cfg.MemcardsDir, Path.GetFileName(name));
                if (!File.Exists(src)) { await SendJsonAsync(res, 404, new { ok = false, error = "Cartão não encontrado." }); return; }
                string backupDir = Path.Combine(cfg.MemcardsDir, "backups");
                Directory.CreateDirectory(backupDir);
                string dst = Path.Combine(backupDir, $"{Path.GetFileNameWithoutExtension(src)}_{DateTime.Now:yyyyMMdd_HHmmss}.ps2");
                File.Copy(src, dst, overwrite: true);
                await SendJsonAsync(res, 200, new { ok = true, backupPath = dst, fileName = Path.GetFileName(dst) });
                return;
            }

            // =========================================================================
            // 4. Cheats Library (GameShark / Action Replay .pnach Toggles)
            // =========================================================================
            if (path == "/api/enhancements/cheats" && req.HttpMethod == "GET")
            {
                string serial = req.QueryString["serial"] ?? "PS2-DISC";
                string title = req.QueryString["title"] ?? "";
                await SendJsonAsync(res, 200, _enhancements.ListGameCheats(serial, title));
                return;
            }

            if (path == "/api/enhancements/cheats/toggle" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                string serial = r.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "") : "";
                int idx = r.TryGetProperty("index", out var ip) ? ip.GetInt32() : -1;
                bool enabled = r.TryGetProperty("enabled", out var ep) && ep.ValueKind == JsonValueKind.True;
                await SendJsonAsync(res, 200, _enhancements.ToggleGameCheat(serial, idx, enabled));
                return;
            }

            if (path == "/api/enhancements/cheats/add" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                string serial = r.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "") : "";
                string name = r.TryGetProperty("name", out var np) ? (np.GetString() ?? "") : "";
                string desc = r.TryGetProperty("description", out var dp) ? (dp.GetString() ?? "") : "";
                string code = r.TryGetProperty("patchCode", out var cp) ? (cp.GetString() ?? "") : "";
                await SendJsonAsync(res, 200, _enhancements.AddGameCheat(serial, name, desc, code));
                return;
            }

            // =========================================================================
            // 5. Real PS5 Activity Cards (Save-State Phase Bookmarks)
            // =========================================================================
            if (path == "/api/activities" && req.HttpMethod == "GET")
            {
                string gamePath = req.QueryString["path"] ?? "";
                var cfg = _storage.LoadConfig();
                var list = cfg.ActivityCards
                    .Where(a => string.IsNullOrEmpty(gamePath) || string.Equals(a.GamePath, gamePath, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(a => a.CreatedAt)
                    .Select(a => new
                    {
                        id = a.Id,
                        gamePath = a.GamePath,
                        serial = a.Serial,
                        title = a.Title,
                        slot = a.Slot,
                        thumbnailUrl = (!string.IsNullOrEmpty(a.ThumbnailPath) && File.Exists(a.ThumbnailPath))
                            ? $"/api/cover?file={Uri.EscapeDataString(a.ThumbnailPath)}" : null,
                        createdAt = a.CreatedAt,
                    }).ToList();
                await SendJsonAsync(res, 200, new { ok = true, items = list });
                return;
            }

            if (path == "/api/activities/create" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                string title = r.TryGetProperty("title", out var tp) ? (tp.GetString() ?? "Momento Salvo") : "Momento Salvo";
                int slot = r.TryGetProperty("slot", out var sp) ? Math.Clamp(sp.GetInt32(), 0, 4) : 0;

                string activePath = "", activeSerial = "PS2-DISC";
                bool isRunningNow, savedOk = false;
                lock (_engineGate)
                {
                    isRunningNow = _active.IsRunning;
                    if (isRunningNow)
                    {
                        activePath = _active.ActivePath;
                        activeSerial = string.IsNullOrEmpty(_active.ActiveSerial) ? "PS2-DISC" : _active.ActiveSerial;
                        var sr = _active.SaveState(slot);
                        savedOk = sr.ok;
                    }
                }
                if (!isRunningNow)
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "Inicie um jogo primeiro para criar um Cartão de Atividade." });
                    return;
                }

                var cfg = _storage.LoadConfig();
                string? thumbPath = null;
                try
                {
                    byte[] png = _pcsx2.LiveScreenshotProvider?.Invoke() ?? Array.Empty<byte>();
                    if (png.Length > 1000)
                    {
                        Directory.CreateDirectory(cfg.SnapshotsDir);
                        thumbPath = Path.Combine(cfg.SnapshotsDir, $"activity_{activeSerial}_slot{slot}_{DateTime.Now:yyyyMMdd_HHmmss}.png");
                        await File.WriteAllBytesAsync(thumbPath, png);
                    }
                }
                catch { }

                var card = new ActivityCardEntry
                {
                    Id = Guid.NewGuid().ToString("N")[..10],
                    GamePath = activePath,
                    Serial = activeSerial,
                    Title = string.IsNullOrWhiteSpace(title) ? $"Fase • Slot {slot + 1}" : title.Trim(),
                    Slot = slot,
                    ThumbnailPath = thumbPath,
                    CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                };
                cfg.ActivityCards.RemoveAll(a => string.Equals(a.GamePath, activePath, StringComparison.OrdinalIgnoreCase) && a.Slot == slot);
                cfg.ActivityCards.Insert(0, card);
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, savedState = savedOk, card });
                return;
            }

            if (path == "/api/activities/launch" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string id = doc.RootElement.TryGetProperty("id", out var ip) ? (ip.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                var card = cfg.ActivityCards.FirstOrDefault(a => a.Id == id);
                if (card == null) { await SendJsonAsync(res, 404, new { ok = false, error = "Cartão de Atividade não encontrado." }); return; }

                bool alreadyRunning;
                lock (_engineGate)
                {
                    alreadyRunning = _active.IsRunning && string.Equals(_active.ActivePath, card.GamePath, StringComparison.OrdinalIgnoreCase);
                }

                if (!alreadyRunning)
                {
                    (bool ok, string err) bootRes;
                    lock (_engineGate) { bootRes = LaunchTitle("default", card.GamePath, card.Title, card.Slot); }
                    if (!bootRes.ok) { await SendJsonAsync(res, 400, new { ok = false, error = bootRes.err }); return; }
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(2600);
                        lock (_engineGate) { if (_active.IsRunning) _active.LoadState(card.Slot); }
                    });
                }
                else
                {
                    lock (_engineGate) { _active.LoadState(card.Slot); }
                }
                await SendJsonAsync(res, 200, new { ok = true, slot = card.Slot, title = card.Title, externalRenderer = _pcsx2.IsRunning });
                return;
            }

            if (path == "/api/activities/delete" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string id = doc.RootElement.TryGetProperty("id", out var ip) ? (ip.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                cfg.ActivityCards.RemoveAll(a => a.Id == id);
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true });
                return;
            }

            // =========================================================================
            // 6. DualSense Advanced Lightbar RGB Control
            // =========================================================================
            if (path == "/api/dualsense/led" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string color = doc.RootElement.TryGetProperty("color", out var cp) ? (cp.GetString() ?? "#58c4ff") : "#58c4ff";
                bool flashGold = doc.RootElement.TryGetProperty("flashTrophy", out var fp) && fp.ValueKind == JsonValueKind.True;
                if (flashGold) { _dualsense.FlashTrophyGold(); await SendJsonAsync(res, 200, new { ok = true, flashed = true }); return; }
                await SendJsonAsync(res, 200, _dualsense.SetLightbarHex(color));
                return;
            }

            if (path == "/api/trophies/test" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string? gameTitle = doc.RootElement.TryGetProperty("gameTitle", out var gt) ? gt.GetString() : null;
                string? tier = doc.RootElement.TryGetProperty("tier", out var tr) ? tr.GetString() : "gold";
                var created = _trophies.EnqueueTestTrophy(gameTitle, tier);
                await SendJsonAsync(res, 200, new { ok = true, trophy = created });
                return;
            }

            if (path == "/api/discord/status" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _discord.GetStatus());
                return;
            }

            if (path == "/api/clips/status" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _clipRecorder.GetStatus());
                return;
            }

            if (path == "/api/clips/save" && req.HttpMethod == "POST")
            {
                var clipRes = await SaveLast30SecondsClipAsync();
                await SendJsonAsync(res, 200, clipRes);
                return;
            }

            if (path == "/api/game/enhancements" && req.HttpMethod == "GET")
            {
                string serial = req.QueryString["serial"] ?? "PS2-DISC";
                await SendJsonAsync(res, 200, _enhancements.GetGameEnhancementStatus(serial));
                return;
            }

            if (path == "/api/game/patch-60fps" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string serial = doc.RootElement.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "PS2-DISC") : "PS2-DISC";
                string title = doc.RootElement.TryGetProperty("title", out var tp) ? (tp.GetString() ?? serial) : serial;
                var patchRes = await _enhancements.DownloadAndApply60FpsPatchAsync(serial, title);
                await SendJsonAsync(res, 200, patchRes);
                return;
            }

            if (path == "/api/game/textures/install" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string serial = doc.RootElement.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "PS2-DISC") : "PS2-DISC";
                string urlOrPath = doc.RootElement.TryGetProperty("url", out var up) ? (up.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(urlOrPath))
                {
                    urlOrPath = await ShowStaFileDialogAsync("zip");
                    if (string.IsNullOrWhiteSpace(urlOrPath))
                    {
                        await SendJsonAsync(res, 200, new { ok = false, cancelled = true });
                        return;
                    }
                }
                var texRes = await _enhancements.InstallTexturePackFromZipAsync(serial, urlOrPath);
                await SendJsonAsync(res, 200, texRes);
                return;
            }

            if (path == "/api/game/textures/open" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string serial = doc.RootElement.TryGetProperty("serial", out var sp) ? (sp.GetString() ?? "PS2-DISC") : "PS2-DISC";
                string dir = _enhancements.GetTexturesDir(serial);
                Directory.CreateDirectory(dir);
                _enhancements.EnableTextureReplacementSettings();
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
                await SendJsonAsync(res, 200, new { ok = true, dir });
                return;
            }

            if (path == "/api/emu/screenshot" && req.HttpMethod == "POST")
            {
                var cfg = _storage.LoadConfig();
                Directory.CreateDirectory(cfg.SnapshotsDir);
                string serial;
                byte[] png;
                lock (_engineGate)
                {
                    if (_rpcs3.IsRunning)
                    {
                        serial = string.IsNullOrEmpty(_rpcs3.ActiveTitleId) ? "PS3" : _rpcs3.ActiveTitleId;
                        png = _rpcs3.ExportPng();
                    }
                    else
                    {
                        serial = string.IsNullOrEmpty(_active.ActiveSerial) ? "PCS5" : _active.ActiveSerial;
                        png = _active.ExportPng();
                    }
                }
                string fileName = $"{serial}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                string outPath = Path.Combine(cfg.SnapshotsDir, fileName);
                await File.WriteAllBytesAsync(outPath, png);
                await SendJsonAsync(res, 200, new { ok = true, fileName, path = outPath });
                return;
            }

            if (path == "/api/config" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _storage.LoadConfig());
                return;
            }

            if (path == "/api/engine/ini" && req.HttpMethod == "GET")
            {
                Dictionary<string, Dictionary<string, string>> sections;
                lock (_engineGate) { sections = _pcsx2.ReadAllIniSettings(); }
                await SendJsonAsync(res, 200, new { ok = true, sections });
                return;
            }

            if (path == "/api/engine/ini" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                string section = root.TryGetProperty("section", out var sP) ? (sP.GetString() ?? "") : "";
                string key = root.TryGetProperty("key", out var kP) ? (kP.GetString() ?? "") : "";
                string val = root.TryGetProperty("value", out var vP) ? (vP.ValueKind == JsonValueKind.String ? (vP.GetString() ?? "") : vP.ToString()) : "";
                if (string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(key))
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "section e key obrigatórios." });
                    return;
                }
                lock (_engineGate) { _pcsx2.ApplyIniKey(section, key, val); }
                await SendJsonAsync(res, 200, new { ok = true, section, key, value = val });
                return;
            }

            if (path == "/api/engine/ini/batch" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                string section = root.TryGetProperty("section", out var sP) ? (sP.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(section) || !root.TryGetProperty("entries", out var entP) || entP.ValueKind != JsonValueKind.Object)
                {
                    await SendJsonAsync(res, 400, new { ok = false, error = "section e entries obrigatórios." });
                    return;
                }
                var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var prop in entP.EnumerateObject())
                {
                    entries[prop.Name] = prop.Value.ValueKind == JsonValueKind.String ? (prop.Value.GetString() ?? "") : prop.Value.ToString();
                }
                lock (_engineGate) { _pcsx2.ApplyIniBatch(section, entries); }
                await SendJsonAsync(res, 200, new { ok = true, section, count = entries.Count });
                return;
            }

            if (path == "/api/config" && req.HttpMethod == "POST")
            {
                string bodyStr = await ReadBodyStringAsync(req);
                PCS5ConfigData cfg;
                lock (_engineGate)
                {
                    cfg = _storage.LoadConfig();
                    ApplyConfigPatch(cfg, bodyStr);
                    EnsureUsersInitialized(cfg);
                    SaveActiveUserSnapshot(cfg);
                    _storage.SaveConfig(cfg);
                    ConfigureEngines(cfg);
                    SyncPatchedKeysToPcsx2Ini(bodyStr, cfg);
                    _rpcs3.EnsureGuiSuppressedAndConfigSynced(cfg);
                    if (_pcsx2.IsRunning)
                    {
                        _pcsx2.ApplyLiveUpscale(cfg.Upscale);
                    }
                }
                await SendJsonAsync(res, 200, cfg);
                return;
            }

            if (path == "/api/games" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                var ps2Games = _storage.ScanGames(cfg);
                var ps3Games = _rpcs3.ScanPs3Games(cfg.Ps3GamesDirs);
                var allGames = new List<object>(ps2Games.Count + ps3Games.Count);
                foreach (var g in ps2Games) allGames.Add(g);
                foreach (var g in ps3Games)
                {
                    string coverUrl = !string.IsNullOrEmpty(g.IconPath)
                        ? $"/api/cover?file={Uri.EscapeDataString(g.IconPath)}"
                        : "";
                    string backdropUrl = !string.IsNullOrEmpty(g.BackdropPath)
                        ? $"/api/cover?file={Uri.EscapeDataString(g.BackdropPath)}"
                        : coverUrl;
                    allGames.Add(new Dictionary<string, object?>
                    {
                        ["id"] = g.Id,
                        ["title"] = g.Title,
                        ["serial"] = g.TitleId,
                        ["platform"] = "ps3",
                        ["path"] = g.EbootPath,
                        ["fileName"] = "EBOOT.BIN",
                        ["ext"] = ".bin",
                        ["sizeBytes"] = g.SizeBytes,
                        ["coverUrl"] = coverUrl,
                        ["backdropUrl"] = backdropUrl,
                        ["gradient"] = "linear-gradient(135deg, #0b1224 0%, #1d4ed8 55%, #020617 100%)",
                        ["favorite"] = cfg.Favorites.Contains(g.EbootPath, StringComparer.OrdinalIgnoreCase),
                        ["playMinutes"] = cfg.PlayTimes.TryGetValue(g.EbootPath, out var mins) ? mins : 0,
                        ["isDemo"] = false,
                        ["region"] = g.TitleId.Length >= 3 ? (g.TitleId[2] == 'U' ? "NTSC-U" : g.TitleId[2] == 'E' ? "PAL" : g.TitleId[2] == 'J' ? "NTSC-J" : "PS3") : "PS3",
                    });
                }
                var ps3Status = _rpcs3.GetFirmwareStatus();
                await SendJsonAsync(res, 200, new
                {
                    games = allGames,
                    hasLocalGames = allGames.Count > 1,
                    coreReady = true,
                    pcsx2Ready = _lrps2.IsAvailable,
                    rpcs3Ready = ps3Status.EngineReady,
                    ps3FirmwareInstalled = ps3Status.FirmwareInstalled,
                    ps3FirmwareVersion = ps3Status.FirmwareVersion,
                    ps3GamesCount = ps3Games.Count,
                });
                return;
            }

            if (path == "/api/ps3/status" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                var st = _rpcs3.GetFirmwareStatus();
                var ps3Games = _rpcs3.ScanPs3Games(cfg.Ps3GamesDirs);
                await SendJsonAsync(res, 200, new
                {
                    ok = true,
                    engineReady = st.EngineReady,
                    enginePath = st.EnginePath,
                    firmwareInstalled = st.FirmwareInstalled,
                    firmwareVersion = st.FirmwareVersion,
                    firmwareDir = st.FirmwareDir,
                    gamesDirs = cfg.Ps3GamesDirs,
                    gamesCount = ps3Games.Count,
                    renderer = cfg.Ps3Renderer,
                    resolutionScale = cfg.Ps3ResolutionScale,
                    aspectRatio = cfg.Ps3AspectRatio,
                    anisotropy = cfg.Ps3Anisotropy,
                    vsync = cfg.Ps3Vsync,
                    frameLimit = cfg.Ps3FrameLimit,
                    writeColorBuffers = cfg.Ps3WriteColorBuffers,
                    readColorBuffers = cfg.Ps3ReadColorBuffers,
                    strictRendering = cfg.Ps3StrictRendering,
                    shaderMode = cfg.Ps3ShaderMode,
                    spuBlockSize = cfg.Ps3SpuBlockSize,
                    spuThreads = cfg.Ps3SpuThreads,
                    audioVolume = cfg.Ps3AudioVolume,
                    timeStretching = cfg.Ps3TimeStretching,
                    consoleLanguage = cfg.Ps3ConsoleLanguage,
                    padHandler = cfg.Ps3PadHandler,
                    showFps = cfg.Ps3ShowFps,
                });
                return;
            }

            if (path == "/api/ps3/import-firmware" && req.HttpMethod == "POST")
            {
                string picked = await ShowStaFileDialogAsync("ps3fw");
                if (string.IsNullOrWhiteSpace(picked))
                {
                    await SendJsonAsync(res, 200, new { ok = false, cancelled = true });
                    return;
                }
                var r = await _rpcs3.InstallFirmwareAsync(picked);
                var st = _rpcs3.GetFirmwareStatus();
                await SendJsonAsync(res, r.Ok ? 200 : 400, new
                {
                    ok = r.Ok,
                    message = r.Message,
                    firmwareInstalled = st.FirmwareInstalled,
                    firmwareVersion = st.FirmwareVersion,
                });
                return;
            }

            if (path == "/api/ps3/install-pkg" && req.HttpMethod == "POST")
            {
                string pkg = await ShowStaFileDialogAsync("ps3pkg");
                if (string.IsNullOrWhiteSpace(pkg))
                {
                    await SendJsonAsync(res, 200, new { ok = false, cancelled = true });
                    return;
                }
                string? matchingRap = null;
                try
                {
                    string dir = Path.GetDirectoryName(pkg) ?? "";
                    string baseName = Path.GetFileNameWithoutExtension(pkg);
                    string candidate = Path.Combine(dir, baseName + ".rap");
                    if (File.Exists(candidate)) matchingRap = candidate;
                }
                catch { }
                var r = await _rpcs3.InstallPkgAsync(pkg, matchingRap);
                await SendJsonAsync(res, r.Ok ? 200 : 400, new { ok = r.Ok, message = r.Message });
                return;
            }

            if (path == "/api/ps3/add-dir" && req.HttpMethod == "POST")
            {
                string dir = await ShowStaFileDialogAsync("folder");
                if (string.IsNullOrWhiteSpace(dir))
                {
                    await SendJsonAsync(res, 200, new { ok = false, cancelled = true });
                    return;
                }
                var cfg = _storage.LoadConfig();
                if (!cfg.Ps3GamesDirs.Contains(dir, StringComparer.OrdinalIgnoreCase))
                {
                    cfg.Ps3GamesDirs.Add(dir);
                    _storage.SaveConfig(cfg);
                }
                await SendJsonAsync(res, 200, new { ok = true, dir, gamesDirs = cfg.Ps3GamesDirs });
                return;
            }

            if (path == "/api/ps3/remove-dir" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string dir = doc.RootElement.TryGetProperty("dir", out var dp) ? (dp.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                cfg.Ps3GamesDirs.RemoveAll(d => string.Equals(d, dir, StringComparison.OrdinalIgnoreCase));
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, gamesDirs = cfg.Ps3GamesDirs });
                return;
            }

            if (path == "/api/ps3/saves" && req.HttpMethod == "GET")
            {
                var saves = _rpcs3.ListPs3Saves();
                await SendJsonAsync(res, 200, new { ok = true, saves, count = saves.Count });
                return;
            }

            if (path == "/api/ps3/saves/backup" && req.HttpMethod == "POST")
            {
                var r = _rpcs3.BackupPs3Saves(_storage.DataDir);
                await SendJsonAsync(res, r.Ok ? 200 : 400, new { ok = r.Ok, fileName = r.FileName, error = r.Error });
                return;
            }

            if (path == "/api/ps3/local-coop" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string preset = doc.RootElement.TryGetProperty("preset", out var pr) ? (pr.GetString() ?? "2pads") : "2pads";
                bool ok = _rpcs3.ApplyLocalCoopPreset(preset);
                await SendJsonAsync(res, ok ? 200 : 500, new { ok, preset });
                return;
            }

            if (path == "/api/ps3/game-override" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var r = doc.RootElement;
                string tid = r.TryGetProperty("titleId", out var tp) ? (tp.GetString() ?? "") : "";
                int scale = r.TryGetProperty("resolutionScale", out var sp) ? sp.GetInt32() : 150;
                string fl = r.TryGetProperty("frameLimit", out var fp) ? (fp.GetString() ?? "Auto") : "Auto";
                bool wcb = r.TryGetProperty("wcb", out var wp) && wp.GetBoolean();
                bool rcb = r.TryGetProperty("rcb", out var rp) && rp.GetBoolean();
                bool strict = r.TryGetProperty("strict", out var stp) && stp.GetBoolean();
                string spu = r.TryGetProperty("spuBlock", out var sbp) ? (sbp.GetString() ?? "Safe") : "Safe";
                bool ok = _rpcs3.SavePerGameConfig(tid, scale, fl, wcb, rcb, strict, spu);
                await SendJsonAsync(res, ok ? 200 : 400, new { ok, titleId = tid });
                return;
            }

            if (path == "/api/ps3/trophies" && req.HttpMethod == "GET")
            {
                string? titleFilter = req.QueryString["title"];
                var items = _rpcs3.ReadPs3Trophies(titleFilter);
                await SendJsonAsync(res, 200, new { ok = true, items, count = items.Count });
                return;
            }

            if (path == "/api/project-status" && req.HttpMethod == "GET")
            {
                object status;
                lock (_engineGate)
                {
                    var cfg = _storage.LoadConfig();
                    status = BuildSystemStatus(cfg);
                }
                await SendJsonAsync(res, 200, status);
                return;
            }

            if (path == "/api/system-stats" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                await SendJsonAsync(res, 200, BuildSystemStats(cfg));
                return;
            }

            if (path == "/api/launch" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                string mode = root.TryGetProperty("mode", out var mP) ? (mP.GetString() ?? "default") : "default";
                string gamePath = root.TryGetProperty("gamePath", out var gP) ? (gP.GetString() ?? "") : "";
                string title = root.TryGetProperty("title", out var tP) ? (tP.GetString() ?? "") : "";
                string platform = root.TryGetProperty("platform", out var plP) ? (plP.GetString() ?? "") : "";
                string serial = root.TryGetProperty("serial", out var serP) ? (serP.GetString() ?? "") : "";
                int? loadSlot = root.TryGetProperty("loadSlot", out var lP) && lP.ValueKind == JsonValueKind.Number ? lP.GetInt32() : null;

                bool isPs3 = string.Equals(platform, "ps3", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "ps3", StringComparison.OrdinalIgnoreCase)
                    || gamePath.EndsWith("EBOOT.BIN", StringComparison.OrdinalIgnoreCase);

                (bool ok, string error) result;
                bool externalRenderer;
                lock (_engineGate)
                {
                    if (isPs3)
                    {
                        _active.Stop();
                        var cfg = _storage.LoadConfig();
                        var r3 = _rpcs3.Launch(gamePath, string.IsNullOrWhiteSpace(title) ? "PlayStation 3" : title, serial, cfg);
                        result = (r3.Ok, r3.Ok ? "" : r3.Message);
                        externalRenderer = r3.Ok;
                        if (r3.Ok)
                        {
                            _sessionGamePath = gamePath;
                            _sessionStartedAt = DateTimeOffset.UtcNow;
                            cfg.RecentGames.RemoveAll(r => string.Equals(r.Path, gamePath, StringComparison.OrdinalIgnoreCase));
                            cfg.RecentGames.Insert(0, new RecentGameEntry { Title = string.IsNullOrWhiteSpace(title) ? "PlayStation 3" : title, Serial = serial, Path = gamePath, LastPlayedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
                            if (cfg.RecentGames.Count > 12) cfg.RecentGames.RemoveRange(12, cfg.RecentGames.Count - 12);
                            SaveActiveUserSnapshot(cfg);
                            _storage.SaveConfig(cfg);
                            _discord.SetPlayingPresence(string.IsNullOrWhiteSpace(title) ? "PlayStation 3" : title, serial, $"PS3 • {cfg.Ps3Renderer}", cfg.Ps3ResolutionScale >= 300 ? 6 : cfg.Ps3ResolutionScale >= 200 ? 4 : 3);
                        }
                    }
                    else
                    {
                        _rpcs3.Stop();
                        result = LaunchTitle(mode, gamePath, title, loadSlot);
                        externalRenderer = result.ok && ReferenceEquals(_active, _pcsx2);
                    }
                }
                await SendJsonAsync(res, result.ok ? 200 : 400, new { result.ok, result.error, externalRenderer, platform = isPs3 ? "ps3" : "ps2" });
                return;
            }

            if (path == "/api/game/active" && req.HttpMethod == "GET")
            {
                if (_rpcs3.IsRunning)
                {
                    await SendJsonAsync(res, 200, new
                    {
                        running = true,
                        paused = _rpcs3.IsPaused,
                        pineConnected = true,
                        externalRenderer = true,
                        platform = "ps3",
                        game = new
                        {
                            title = _rpcs3.ActiveTitle,
                            serial = _rpcs3.ActiveTitleId,
                            path = _rpcs3.ActivePath,
                            elapsedSeconds = (int)Math.Max(0, (DateTimeOffset.UtcNow - _rpcs3.StartedAt).TotalSeconds),
                            fps = 60,
                            mips = 0,
                        },
                    });
                    return;
                }
                TelemetrySnapshot snap;
                bool pineOk;
                bool externalRenderer;
                lock (_engineGate)
                {
                    snap = _active.GetTelemetrySnapshot();
                    externalRenderer = ReferenceEquals(_active, _pcsx2);
                    pineOk = externalRenderer ? _pcsx2.IsPineConnected() : snap.Running;
                }
                await SendJsonAsync(res, 200, new
                {
                    running = snap.Running,
                    paused = snap.Paused,
                    pineConnected = pineOk,
                    externalRenderer,
                    platform = "ps2",
                    game = snap.Running ? new { title = snap.Title, serial = snap.Serial, path = snap.FilePath, elapsedSeconds = snap.ElapsedSeconds, fps = snap.Fps, mips = snap.Mips } : null,
                });
                return;
            }

            if (path == "/api/game/savestates" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                string serial = req.QueryString["serial"] ?? "";
                string safe = string.Concat(serial.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
                var slots = new List<object>();
                if (!string.IsNullOrEmpty(safe) && Directory.Exists(cfg.SavestatesDir))
                {
                    for (int s = 0; s < 10; s++)
                    {
                        string f = Path.Combine(cfg.SavestatesDir, $"{safe}.{s:00}.pcs5s");
                        string? foundFile = File.Exists(f) ? f : Directory.GetFiles(cfg.SavestatesDir, $"{safe}*.{s:00}.p2s").FirstOrDefault();
                        if (foundFile != null)
                        {
                            var fi = new FileInfo(foundFile);
                            string thumbFile = foundFile + ".png";
                            string? thumbUrl = File.Exists(thumbFile) ? $"/api/cover?file={Uri.EscapeDataString(thumbFile)}" : null;
                            slots.Add(new { slot = s, fileName = fi.Name, sizeBytes = fi.Length, modifiedAt = fi.LastWriteTimeUtc.ToString("O"), thumbUrl });
                        }
                    }
                }
                await SendJsonAsync(res, 200, new { serial, slots });
                return;
            }

            if (path == "/api/game/savestate" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                int slot = doc.RootElement.TryGetProperty("slot", out var sP) ? Math.Clamp(sP.GetInt32(), 0, 9) : 0;
                (bool ok, string outPath, string error) result;
                byte[]? thumbPng = null;
                lock (_engineGate)
                {
                    if (_rpcs3.IsRunning)
                    {
                        result = _rpcs3.SaveState(slot);
                        if (result.ok) { try { thumbPng = _rpcs3.ExportPng(); } catch { } }
                    }
                    else
                    {
                        result = _active.SaveState(slot);
                        if (result.ok)
                        {
                            try { thumbPng = _active.ExportPng(); } catch { }
                        }
                    }
                }
                string? thumbUrl = null;
                if (result.ok && thumbPng != null && !string.IsNullOrEmpty(result.outPath))
                {
                    string thumbPath = result.outPath + ".png";
                    try
                    {
                        await File.WriteAllBytesAsync(thumbPath, thumbPng);
                        thumbUrl = $"/api/cover?file={Uri.EscapeDataString(thumbPath)}";
                    }
                    catch { }
                }
                await SendJsonAsync(res, result.ok ? 200 : 400, new { ok = result.ok, slot, path = result.outPath, thumbUrl, error = result.error });
                return;
            }

            if (path == "/api/game/loadstate" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                int slot = doc.RootElement.TryGetProperty("slot", out var sP) ? Math.Clamp(sP.GetInt32(), 0, 9) : 0;
                (bool ok, string error) result;
                lock (_engineGate) { result = _rpcs3.IsRunning ? _rpcs3.LoadState(slot, _storage.LoadConfig()) : _active.LoadState(slot); }
                await SendJsonAsync(res, result.ok ? 200 : 400, new { ok = result.ok, slot, error = result.error });
                return;
            }

            if (path == "/api/favorite" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string key = doc.RootElement.GetProperty("key").GetString() ?? "";
                var cfg = _storage.LoadConfig();
                bool fav;
                if (cfg.Favorites.Contains(key)) { cfg.Favorites.Remove(key); fav = false; }
                else { cfg.Favorites.Add(key); fav = true; }
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { favorite = fav, favorites = cfg.Favorites });
                return;
            }

            if (path == "/api/performance-profile" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string profile = doc.RootElement.GetProperty("profile").GetString() ?? "balanced";
                PCS5ConfigData cfg;
                lock (_engineGate)
                {
                    cfg = _storage.LoadConfig();
                    cfg.PerformanceProfile = profile;
                    switch (profile)
                    {
                        case "fidelity": cfg.Upscale = 4; cfg.Widescreen = true; cfg.LinearFilter = true; cfg.SpeedMultiplier = 1.0; cfg.Ps3ResolutionScale = 200; cfg.Ps3AspectRatio = "16:9"; cfg.Ps3SpuBlockSize = "Mega"; break;
                        case "balanced": cfg.Upscale = 2; cfg.Widescreen = true; cfg.LinearFilter = true; cfg.SpeedMultiplier = 1.0; cfg.Ps3ResolutionScale = 150; cfg.Ps3AspectRatio = "16:9"; cfg.Ps3SpuBlockSize = "Mega"; break;
                        case "performance": cfg.Upscale = 1; cfg.Widescreen = true; cfg.LinearFilter = false; cfg.SpeedMultiplier = 1.0; cfg.Ps3ResolutionScale = 100; cfg.Ps3AspectRatio = "16:9"; cfg.Ps3SpuBlockSize = "Mega"; break;
                        case "classic": cfg.Upscale = 1; cfg.Widescreen = false; cfg.LinearFilter = false; cfg.SpeedMultiplier = 1.0; cfg.Ps3ResolutionScale = 100; cfg.Ps3AspectRatio = "4:3"; cfg.Ps3SpuBlockSize = "Safe"; break;
                    }
                    _rpcs3.EnsureGuiSuppressedAndConfigSynced(cfg);
                    _storage.SaveConfig(cfg);
                    ConfigureEngines(cfg);
                    if (_pcsx2.IsRunning)
                    {
                        _pcsx2.ApplyLiveUpscale(cfg.Upscale);
                    }
                }
                await SendJsonAsync(res, 200, new { ok = true, profile, config = cfg });
                return;
            }

            if (path == "/api/game/override" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                string key = root.GetProperty("key").GetString() ?? "";
                var cfg = _storage.LoadConfig();
                if (root.TryGetProperty("clear", out var cl) && cl.GetBoolean())
                {
                    cfg.GameOverrides.Remove(key);
                }
                else if (root.TryGetProperty("override", out var ovEl))
                {
                    cfg.GameOverrides.TryGetValue(key, out var cur);
                    cur ??= new GameOverrideEntry();
                    if (ovEl.TryGetProperty("title", out var t)) cur.Title = t.GetString();
                    if (ovEl.TryGetProperty("customCover", out var cc)) cur.CustomCover = cc.GetString();
                    if (ovEl.TryGetProperty("themeAudio", out var ta)) cur.ThemeAudio = ta.GetString();
                    if (ovEl.TryGetProperty("previewVideo", out var pv)) cur.PreviewVideo = pv.GetString();
                    if (ovEl.TryGetProperty("profile", out var pr)) cur.Profile = pr.GetString();
                    if (ovEl.TryGetProperty("upscale", out var up)) cur.Upscale = up.ValueKind == JsonValueKind.Number ? up.GetInt32() : null;
                    if (ovEl.TryGetProperty("renderer", out var rd)) cur.Renderer = rd.GetString();
                    if (ovEl.TryGetProperty("widescreen", out var ws)) cur.Widescreen = ws.ValueKind is JsonValueKind.True or JsonValueKind.False ? ws.GetBoolean() : null;
                    if (ovEl.TryGetProperty("noInterlacing", out var ni)) cur.NoInterlacing = ni.ValueKind is JsonValueKind.True or JsonValueKind.False ? ni.GetBoolean() : null;
                    if (ovEl.TryGetProperty("cheats", out var ch)) cur.Cheats = ch.ValueKind is JsonValueKind.True or JsonValueKind.False ? ch.GetBoolean() : null;
                    if (ovEl.TryGetProperty("anisotropy", out var an)) cur.Anisotropy = an.ValueKind == JsonValueKind.Number ? an.GetInt32() : null;
                    if (ovEl.TryGetProperty("shader", out var sh)) cur.Shader = sh.GetString();
                    cfg.GameOverrides[key] = cur;
                }
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, gameOverrides = cfg.GameOverrides });
                return;
            }

            if (path == "/api/memcards" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _storage.ListMemcards(_storage.LoadConfig()));
                return;
            }

            if (path == "/api/memcards/create" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string name = doc.RootElement.TryGetProperty("name", out var nP) ? (nP.GetString() ?? "Mcd-PCS5.ps2") : "Mcd-PCS5.ps2";
                if (!name.EndsWith(".ps2", StringComparison.OrdinalIgnoreCase)) name += ".ps2";
                var cfg = _storage.LoadConfig();
                Directory.CreateDirectory(cfg.MemcardsDir);
                string target = Path.Combine(cfg.MemcardsDir, Path.GetFileName(name));
                byte[] blank = new byte[8 * 1024 * 1024];
                Array.Fill(blank, (byte)0xFF);
                await File.WriteAllBytesAsync(target, blank);
                await SendJsonAsync(res, 200, _storage.ListMemcards(cfg));
                return;
            }

            if (path == "/api/memcards/delete" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string name = Path.GetFileName(doc.RootElement.GetProperty("name").GetString() ?? "");
                var cfg = _storage.LoadConfig();
                string target = Path.Combine(cfg.MemcardsDir, name);
                if (File.Exists(target)) File.Delete(target);
                await SendJsonAsync(res, 200, _storage.ListMemcards(cfg));
                return;
            }

            if (path == "/api/captures" && req.HttpMethod == "GET")
            {
                await SendJsonAsync(res, 200, _storage.ListCaptures(_storage.LoadConfig()));
                return;
            }

            if (path == "/api/captures/delete" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string fp = doc.RootElement.GetProperty("filePath").GetString() ?? "";
                var cfg = _storage.LoadConfig();
                string resolved = Path.GetFullPath(fp);
                if ((resolved.StartsWith(Path.GetFullPath(cfg.SnapshotsDir), StringComparison.OrdinalIgnoreCase) ||
                     resolved.StartsWith(Path.GetFullPath(cfg.VideosDir), StringComparison.OrdinalIgnoreCase)) &&
                    File.Exists(resolved))
                {
                    File.Delete(resolved);
                }
                await SendJsonAsync(res, 200, _storage.ListCaptures(cfg));
                return;
            }

            if (path == "/api/bios/import" && req.HttpMethod == "POST")
            {
                string picked = await ShowStaFileDialogAsync("bios");
                if (string.IsNullOrEmpty(picked)) { await SendJsonAsync(res, 200, new { ok = false, cancelled = true }); return; }
                var cfg = _storage.LoadConfig();
                Directory.CreateDirectory(cfg.BiosDir);
                string fileName = Path.GetFileName(picked);
                string dest = Path.Combine(cfg.BiosDir, fileName);
                if (!string.Equals(Path.GetFullPath(picked), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                    File.Copy(picked, dest, true);
                cfg.BiosFile = fileName;
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true, file = fileName, bios = _storage.ScanBios(cfg.BiosDir) });
                return;
            }

            if (path == "/api/browse" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string mode = doc.RootElement.TryGetProperty("mode", out var mP) ? (mP.GetString() ?? "folder") : "folder";
                string picked = await ShowStaFileDialogAsync(mode);
                await SendJsonAsync(res, 200, new { path = picked });
                return;
            }

            if (path == "/api/launch-file" && req.HttpMethod == "POST")
            {
                string picked = await ShowStaFileDialogAsync("game");
                if (string.IsNullOrEmpty(picked)) { await SendJsonAsync(res, 200, new { ok = false, cancelled = true }); return; }
                (bool ok, string error) result;
                bool externalRenderer;
                lock (_engineGate)
                {
                    result = LaunchTitle("default", picked, Path.GetFileNameWithoutExtension(picked), null);
                    externalRenderer = result.ok && ReferenceEquals(_active, _pcsx2);
                }
                await SendJsonAsync(res, result.ok ? 200 : 400, new { result.ok, result.error, pickedPath = picked, externalRenderer });
                return;
            }

            if (path == "/api/open-folder" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                string key = doc.RootElement.TryGetProperty("folderKey", out var fP) ? (fP.GetString() ?? "") : "";
                var cfg = _storage.LoadConfig();
                string dir = key switch
                {
                    "Bios" => cfg.BiosDir,
                    "MemoryCards" => cfg.MemcardsDir,
                    "Snapshots" => cfg.SnapshotsDir,
                    "Savestates" => cfg.SavestatesDir,
                    "Covers" => cfg.CoversDir,
                    "Videos" => cfg.VideosDir,
                    _ => _storage.DataDir,
                };
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
                await SendJsonAsync(res, 200, new { ok = true, path = dir });
                return;
            }

            if (path == "/api/covers/download-all" && req.HttpMethod == "POST")
            {
                var cfg = _storage.LoadConfig();
                var games = _storage.ScanGames(cfg);
                int queued = 0;
                foreach (var obj in games)
                {
                    if (obj is Dictionary<string, object?> g &&
                        g.TryGetValue("serial", out var sObj) && sObj is string serial &&
                        !string.IsNullOrWhiteSpace(serial) &&
                        serial is not ("PS2-DISC" or "PCS5-DEMO" or "PS2-ELF") &&
                        (!g.TryGetValue("coverUrl", out var cObj) || cObj == null))
                    {
                        _storage.QueueCoverDownload(serial, cfg.CoversDir);
                        queued++;
                    }
                }
                await SendJsonAsync(res, 200, new { ok = true, queued });
                return;
            }

            if (path == "/api/create-shortcut" && req.HttpMethod == "POST")
            {
                string exe = Path.Combine(_storage.RepoRoot, "PCS5-App", "PCS5.exe");
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PCS5.lnk");
                string ps = $"$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut('{lnk.Replace("'", "''")}'); $s.TargetPath = '{exe.Replace("'", "''")}'; $s.WorkingDirectory = '{Path.GetDirectoryName(exe)!.Replace("'", "''")}'; $s.Save()";
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{ps}\"") { CreateNoWindow = true, UseShellExecute = false });
                await SendJsonAsync(res, 200, new { ok = true, path = lnk });
                return;
            }

            if (path == "/api/setup/complete" && req.HttpMethod == "POST")
            {
                var cfg = _storage.LoadConfig();
                cfg.SetupWizardDone = true;
                _storage.SaveConfig(cfg);
                await SendJsonAsync(res, 200, new { ok = true });
                return;
            }

            if (path == "/api/cover" && req.HttpMethod == "GET")
            {
                string? file = req.QueryString["file"];
                if (string.IsNullOrEmpty(file))
                {
                    res.StatusCode = 404;
                    res.Close();
                    return;
                }
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp" or ".avif" or ".mp4" or ".webm" or ".mkv" or ".avi" or ".mov" or ".m4v" or ".ogv" or ".mp3" or ".ogg" or ".wav" or ".m4a" or ".flac"))
                {
                    res.StatusCode = 403;
                    res.Close();
                    return;
                }
                if (!File.Exists(file))
                {
                    res.StatusCode = 404;
                    res.Close();
                    return;
                }
                await ServeFileAsync(req, res, file);
                return;
            }

            // Static files from web-ps5-ui/public
            string rel = path == "/" ? "index.html" : path.TrimStart('/');
            string fullStatic = Path.GetFullPath(Path.Combine(_publicDir, rel));
            if (!fullStatic.StartsWith(Path.GetFullPath(_publicDir), StringComparison.OrdinalIgnoreCase) || !File.Exists(fullStatic))
            {
                res.StatusCode = 404;
                res.Close();
                return;
            }
            await ServeFileAsync(req, res, fullStatic);
        }
        catch (Exception ex)
        {
            try { await SendJsonAsync(res, 500, new { error = ex.Message }); } catch { }
        }
    }

    private (bool ok, string error) LaunchTitle(string mode, string gamePath, string title, int? loadSlot)
    {
        var cfg = _storage.LoadConfig();
        int effectiveUpscale = cfg.Upscale;
        string effectiveRenderer = cfg.Renderer;
        if (!string.IsNullOrEmpty(gamePath) && cfg.GameOverrides.TryGetValue(gamePath, out var ov))
        {
            if (ov.Upscale.HasValue) effectiveUpscale = Math.Clamp(ov.Upscale.Value, 1, 6);
            if (!string.IsNullOrWhiteSpace(ov.Renderer)) effectiveRenderer = ov.Renderer;
        }
        string cheatsDir = Path.Combine(_lrps2.SystemDir, "pcsx2", "cheats");
        _native.Configure(cfg.SavestatesDir, Math.Clamp(effectiveUpscale, 1, 4), cfg.FrameLimiter, cfg.SpeedMultiplier, effectiveRenderer);
        _lrps2.Configure(cfg.SavestatesDir, Math.Clamp(effectiveUpscale, 1, 4), cfg.FrameLimiter, cfg.SpeedMultiplier, effectiveRenderer);
        _lrps2.ConfigureAdvanced(cfg.Widescreen, cfg.NoInterlacing, cfg.FastBoot, cfg.Anisotropy, cfg.EmuVolume, cfg.Cheats, cfg.SharedMemoryCards);
        _pcsx2.ConfigureFromConfig(cfg, cheatsDir);
        _pcsx2.Configure(cfg.SavestatesDir, effectiveUpscale, cfg.FrameLimiter, cfg.SpeedMultiplier, effectiveRenderer);

        bool isDemo = string.Equals(mode, "demo", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(gamePath, "builtin://pcs5-tech-demo", StringComparison.OrdinalIgnoreCase);
        if (isDemo)
        {
            if (_lrps2.IsRunning)
            {
                try { _lrps2.Stop(); }
                catch (Exception ex) { return (false, ex.Message); }
            }
            var demoRes = _native.BootBuiltinDemo();
            if (demoRes.ok)
            {
                _active = _native;
                if (loadSlot.HasValue) _active.LoadState(loadSlot.Value);
                RecordRecentLaunch(cfg);
            }
            return demoRes;
        }

        var (engine, selectError) = SelectEngine(mode, gamePath);
        if (engine == null)
            return (false, selectError);

        bool usingLrps2 = ReferenceEquals(engine, _lrps2);
        bool usingPcsx2 = ReferenceEquals(engine, _pcsx2);
        string resolvedLrps2Bios = "";
        if (usingLrps2)
        {
            var bios = Lrps2BiosSetup.EnsureBios(_lrps2.SystemDir, cfg.BiosDir, cfg.BiosFile);
            if (!bios.ok)
                return (false, bios.error);
            resolvedLrps2Bios = bios.resolvedBiosPath;
        }

        // Preflight passed: stop any other running engine before switching.
        if (!ReferenceEquals(engine, _native) && _native.IsRunning)
            _native.Stop();
        if (!ReferenceEquals(engine, _lrps2) && _lrps2.IsRunning)
        {
            try { _lrps2.Stop(); }
            catch (Exception ex) { return (false, ex.Message); }
        }
        if (!ReferenceEquals(engine, _pcsx2) && _pcsx2.IsRunning)
            _pcsx2.Stop();

        (bool ok, string error) res;
        if (mode == "bios")
        {
            if (usingPcsx2)
            {
                res = _pcsx2.BootBios("");
            }
            else if (usingLrps2)
            {
                res = _lrps2.BootBios(resolvedLrps2Bios);
            }
            else
            {
                string biosPath = !string.IsNullOrEmpty(cfg.BiosFile)
                    ? Path.Combine(cfg.BiosDir, cfg.BiosFile)
                    : (Directory.Exists(cfg.BiosDir) ? Directory.GetFiles(cfg.BiosDir, "*.bin").FirstOrDefault() ?? "" : "");
                if (string.IsNullOrEmpty(biosPath) || !File.Exists(biosPath))
                    return (false, "Nenhuma BIOS PS2 encontrada em data\\bios\\. Importe um arquivo .bin primeiro.");
                res = _native.BootBios(biosPath);
            }
        }
        else if (gamePath.EndsWith(".elf", StringComparison.OrdinalIgnoreCase))
        {
            res = engine.BootElf(gamePath, title);
        }
        else if (gamePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ||
                 gamePath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ||
                 gamePath.EndsWith(".chd", StringComparison.OrdinalIgnoreCase) ||
                 gamePath.EndsWith(".cso", StringComparison.OrdinalIgnoreCase) ||
                 gamePath.EndsWith(".mdf", StringComparison.OrdinalIgnoreCase) ||
                 gamePath.EndsWith(".nrg", StringComparison.OrdinalIgnoreCase))
        {
            if (usingPcsx2)
            {
                // Apply Per-Game Profile Overrides (Upscale, Renderer, Widescreen, NoInterlacing, Cheats, Anisotropy)
                if (!string.IsNullOrWhiteSpace(gamePath) && cfg.GameOverrides.TryGetValue(gamePath, out var gameOv) && gameOv != null)
                {
                    var effCfg = JsonSerializer.Deserialize<PCS5ConfigData>(JsonSerializer.Serialize(cfg, PCS5Storage.JsonOpts), PCS5Storage.JsonOpts) ?? cfg;
                    if (gameOv.Upscale.HasValue) effCfg.Upscale = Math.Clamp(gameOv.Upscale.Value, 1, 8);
                    if (!string.IsNullOrWhiteSpace(gameOv.Renderer)) effCfg.Renderer = gameOv.Renderer!;
                    if (gameOv.Widescreen.HasValue) effCfg.Widescreen = gameOv.Widescreen.Value;
                    if (gameOv.NoInterlacing.HasValue) effCfg.NoInterlacing = gameOv.NoInterlacing.Value;
                    if (gameOv.Cheats.HasValue) effCfg.Cheats = gameOv.Cheats.Value;
                    if (gameOv.Anisotropy.HasValue) effCfg.Anisotropy = gameOv.Anisotropy.Value;
                    _pcsx2.ConfigureFromConfig(effCfg, Path.Combine(_lrps2.SystemDir, "pcsx2", "cheats"));
                }
                else
                {
                    _pcsx2.ConfigureFromConfig(cfg, Path.Combine(_lrps2.SystemDir, "pcsx2", "cheats"));
                }
                string? realSerial = gamePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)
                    ? PCS5.Core.Kernel.IsoElfLoader.ExtractSerialFromIso(gamePath)
                    : null;
                res = _pcsx2.BootIso(gamePath, realSerial, title);
            }
            else if (usingLrps2)
            {
                // Extract real PS2 serial (SLUS/SCES/SLPM...) from ISO so savestates & captures match library.
                string? realSerial = gamePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)
                    ? PCS5.Core.Kernel.IsoElfLoader.ExtractSerialFromIso(gamePath)
                    : null;
                res = _lrps2.BootIso(gamePath, realSerial, title);
            }
            else if (gamePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ||
                     gamePath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            {
                // Native PS2System.BootIso arg2 is biosPath.
                string? biosPath = !string.IsNullOrEmpty(cfg.BiosFile) ? Path.Combine(cfg.BiosDir, cfg.BiosFile) : null;
                res = _native.BootIso(gamePath, biosPath, title);
            }
            else
            {
                return (false, "Formatos .CHD/.CSO/.MDF/.NRG requerem o motor LRPS2 (pcsx2_libretro.dll).");
            }
        }
        else
        {
            return (false, "Formato não suportado. Use Demo MIPS R5900, .ELF, .ISO, .BIN, .CHD ou .CSO.");
        }

        if (res.ok)
        {
            FlushSessionPlaytime();
            _active = engine;
            _sessionGamePath = _active.ActivePath;
            _sessionStartedAt = DateTimeOffset.UtcNow;
            if (loadSlot.HasValue) _active.LoadState(loadSlot.Value);
            RecordRecentLaunch(cfg);
            _clipRecorder.ClearBuffer();
            _discord.SetPlayingPresence(_active.ActiveTitle, _active.ActiveSerial, effectiveRenderer, effectiveUpscale);
        }
        return res;
    }

    private void FlushSessionPlaytime()
    {
        string? pathToFlush;
        DateTimeOffset started;
        lock (_engineGate)
        {
            pathToFlush = _sessionGamePath;
            started = _sessionStartedAt;
            _sessionGamePath = null;
        }
        if (string.IsNullOrWhiteSpace(pathToFlush)) return;
        double elapsedSec = (DateTimeOffset.UtcNow - started).TotalSeconds;
        if (elapsedSec < 30) return;
        int addMins = Math.Max(1, (int)Math.Round(elapsedSec / 60.0));
        try
        {
            var cfg = _storage.LoadConfig();
            cfg.PlayTimes[pathToFlush] = cfg.PlayTimes.GetValueOrDefault(pathToFlush, 0) + addMins;
            _storage.SaveConfig(cfg);
        }
        catch { }
    }

    private void SyncPatchedKeysToPcsx2Ini(string patchJson, PCS5ConfigData cfg)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(patchJson) ? "{}" : patchJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("renderer", out _))
            {
                int gsRenderer = cfg.Renderer.Trim() switch
                {
                    "Vulkan" or "VK" => 14,
                    "Direct3D 12" or "DX12" => 15,
                    "Direct3D 11" or "DX11" => 3,
                    "OpenGL" or "OGL" => 12,
                    "Software" or "SW" => 13,
                    _ => 14,
                };
                _pcsx2.ApplyIniKey("EmuCore/GS", "Renderer", gsRenderer.ToString());
            }
            if (root.TryGetProperty("upscale", out _)) _pcsx2.ApplyIniKey("EmuCore/GS", "upscale_multiplier", Math.Clamp(cfg.Upscale, 1, 8).ToString());
            if (root.TryGetProperty("widescreen", out _))
            {
                _pcsx2.ApplyIniKey("EmuCore", "EnableWideScreenPatches", cfg.Widescreen ? "true" : "false");
                _pcsx2.ApplyIniKey("EmuCore/GS", "AspectRatio", cfg.Widescreen ? "16:9" : "4:3");
            }
            if (root.TryGetProperty("anisotropy", out _)) _pcsx2.ApplyIniKey("EmuCore/GS", "MaxAnisotropy", cfg.Anisotropy.ToString());
            if (root.TryGetProperty("vsync", out _)) _pcsx2.ApplyIniKey("EmuCore/GS", "VsyncEnable", cfg.Vsync ? "1" : "0");
            if (root.TryGetProperty("noInterlacing", out _)) _pcsx2.ApplyIniKey("EmuCore", "EnableNoInterlacingPatches", cfg.NoInterlacing ? "true" : "false");
            if (root.TryGetProperty("showFps", out _)) _pcsx2.ApplyIniKey("EmuCore/GS", "OsdShowFPS", cfg.ShowFps ? "true" : "false");
            if (root.TryGetProperty("showResolution", out _)) _pcsx2.ApplyIniKey("EmuCore/GS", "OsdShowResolution", cfg.ShowResolution ? "true" : "false");
            if (root.TryGetProperty("emuVolume", out _)) _pcsx2.ApplyIniKey("SPU2/Output", "OutputVolume", Math.Clamp(cfg.EmuVolume, 0, 100).ToString());
            if (root.TryGetProperty("fastBoot", out _)) _pcsx2.ApplyIniKey("EmuCore", "EnableFastBoot", cfg.FastBoot ? "true" : "false");
            if (root.TryGetProperty("cheats", out _)) _pcsx2.ApplyIniKey("EmuCore", "EnableCheats", cfg.Cheats ? "true" : "false");
            if (root.TryGetProperty("rewindEnabled", out _)) _pcsx2.RewindEnabled = cfg.RewindEnabled;
        }
        catch { }
    }

    private void RecordRecentLaunch(PCS5ConfigData cfg)
    {
        cfg.RecentGames.RemoveAll(r => r.Path == _active.ActivePath);
        cfg.RecentGames.Insert(0, new RecentGameEntry
        {
            Path = _active.ActivePath,
            Title = _active.ActiveTitle,
            Serial = _active.ActiveSerial,
            LastPlayedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
        if (cfg.RecentGames.Count > 10) cfg.RecentGames = cfg.RecentGames.Take(10).ToList();
        _storage.SaveConfig(cfg);
    }
    private object BuildSystemStatus(PCS5ConfigData cfg)
    {
        var bios = _storage.ScanBios(cfg.BiosDir);
        var games = _storage.ScanGames(cfg);
        bool hasBios = bios.ValidCount > 0;
        bool hasLocalIso = games.Count > 1;
        bool lrps2DllExists = _lrps2.IsAvailable;
        bool lrps2BiosReady = lrps2DllExists && IsLrps2BiosReady(cfg);
        bool lrps2Ready = lrps2DllExists && lrps2BiosReady;

        var modules = new object[]
        {
            new { id = "ee-cpu", name = "EE CPU MIPS R5900 (PCS5.Core)", status = "ok", weight = 25, score = 25, detail = "Interpretador 64/128-bit próprio (GPR, COP0, COP1 FPU, MMI, COP2)" },
            new { id = "gs-gif", name = "GS Rasterizer + DMAC + GIF", status = "ok", weight = 25, score = 25, detail = $"VRAM 4 MB + GIFtag + Triângulos/Sprites Gouraud ({cfg.Upscale}x)" },
            new { id = "kernel-hle", name = "Kernel HLE PS2 + ISO9660 / ELF32", status = "ok", weight = 20, score = 20, detail = "Parser ISO9660/SYSTEM.CNF, carregador ELF32 e Save States .pcs5s" },
            new { id = "ps5-ui", name = "Console OS PS5 Integrado (.NET 10)", status = "ok", weight = 15, score = 15, detail = "Framebuffer ao vivo 60 FPS, Centro de Controle, Galeria e Alternador" },
            new { id = "bios", name = "BIOS PlayStation 2 (Opcional com HLE)", status = hasBios ? "ok" : "warn", weight = 15, score = hasBios ? 15 : 10, detail = hasBios ? "BIOS real pronta em data\\bios\\" : "Kernel HLE ativo (importe .bin para boot de BIOS real)" },
            new { id = "ps3", name = "Núcleo PlayStation 3 & Firmware", status = _rpcs3.GetFirmwareStatus().FirmwareInstalled ? "ok" : "warn", weight = 0, score = 0, detail = _rpcs3.GetFirmwareStatus().FirmwareInstalled ? $"Núcleo PS3 + Firmware v{_rpcs3.GetFirmwareStatus().FirmwareVersion} prontos" : "Núcleo PS3 embutido; importe PS3UPDAT.PUP em Configurações → PlayStation 3" },
            new { id = "lrps2", name = "Motor LRPS2 (pcsx2_libretro)", status = lrps2Ready ? "ok" : (lrps2DllExists ? "warn" : "warn"), weight = 0, score = 0, detail = lrps2Ready ? "DLL + BIOS prontos para jogos PS2 reais" : (lrps2DllExists ? "DLL encontrada; BIOS PS2 ausente/não pronta" : "DLL ausente. Rode scripts/fetch-lrps2.ps1") },
        };

        int pct = 25 + 25 + 20 + 15 + (hasBios ? 15 : 10);
        return new
        {
            compatibilityPercent = pct,
            bios,
            emulator = new
            {
                repoRoot = _storage.RepoRoot,
                coreExists = true,
                pcs5AppReady = File.Exists(Path.Combine(_storage.RepoRoot, "PCS5-App", "PCS5.exe")),
                coreVersion = "PCS5.Core v1.0 (Clean-Room)",
                pcs5Version = "1.0.0",
            },
            nativeChanges = Array.Empty<object>(),
            modules,
            gamesCount = games.Count,
            hasLocalGames = hasLocalIso,
            lrps2Available = lrps2DllExists,
            lrps2Dll = _lrps2.DllPath,
            lrps2Ready,
            pcsx2OfficialReady = _pcsx2.IsAvailable,
            pcsx2ExePath = _pcsx2.ExePath,
            activeEngine = ReferenceEquals(_active, _pcsx2) ? "pcsx2" : (ReferenceEquals(_active, _lrps2) ? "lrps2" : "native"),
        };
    }
    private object BuildSystemStats(PCS5ConfigData cfg)
    {
        var games = _storage.ScanGames(cfg);
        var mcds = _storage.ListMemcards(cfg);
        var caps = _storage.ListCaptures(cfg);
        int savesCount = Directory.Exists(cfg.SavestatesDir)
            ? Directory.GetFiles(cfg.SavestatesDir, "*.pcs5s").Length
            : 0;

        double? freeGb = null;
        try
        {
            var di = new DriveInfo(Path.GetPathRoot(_storage.RepoRoot)!);
            freeGb = Math.Round(di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 1);
        }
        catch { }

        return new
        {
            gamesCount = games.Count,
            localGamesCount = games.Count,
            memcardsCount = mcds.Cards.Count,
            savestatesCount = savesCount,
            capturesCount = caps.Items.Count,
            recentGames = cfg.RecentGames,
            performanceProfile = cfg.PerformanceProfile,
            diskFreeGB = freeGb,
            coreReady = true,
            appReady = true,
        };
    }

    private static void ApplyConfigPatch(PCS5ConfigData cfg, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("username", out var u)) cfg.Username = u.GetString() ?? "AN0N";
        if (root.TryGetProperty("renderer", out var r)) cfg.Renderer = r.GetString() ?? "Software";
        if (root.TryGetProperty("isoDirs", out var dirs) && dirs.ValueKind == JsonValueKind.Array)
            cfg.IsoDirs = dirs.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        if (root.TryGetProperty("excludedPaths", out var ex) && ex.ValueKind == JsonValueKind.Array)
            cfg.ExcludedPaths = ex.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        if (root.TryGetProperty("biosDir", out var bd)) cfg.BiosDir = bd.GetString() ?? cfg.BiosDir;
        if (root.TryGetProperty("biosFile", out var bf)) cfg.BiosFile = bf.GetString() ?? "";
        if (root.TryGetProperty("coversDir", out var cd)) cfg.CoversDir = cd.GetString() ?? cfg.CoversDir;
        if (root.TryGetProperty("upscale", out var up)) cfg.Upscale = Math.Clamp(up.GetInt32(), 1, 6);
        if (root.TryGetProperty("widescreen", out var ws)) cfg.Widescreen = ws.GetBoolean();
        if (root.TryGetProperty("linearFilter", out var lf)) cfg.LinearFilter = lf.GetBoolean();
        if (root.TryGetProperty("frameLimiter", out var fl)) cfg.FrameLimiter = fl.GetBoolean();
        if (root.TryGetProperty("speedMultiplier", out var sm)) cfg.SpeedMultiplier = Math.Clamp(sm.GetDouble(), 0.25, 4.0);
        if (root.TryGetProperty("vsync", out var vs)) cfg.Vsync = vs.GetBoolean();
        if (root.TryGetProperty("anisotropy", out var an)) cfg.Anisotropy = an.GetInt32();
        if (root.TryGetProperty("noInterlacing", out var ni)) cfg.NoInterlacing = ni.GetBoolean();
        if (root.TryGetProperty("showFps", out var sf)) cfg.ShowFps = sf.GetBoolean();
        if (root.TryGetProperty("showResolution", out var sr)) cfg.ShowResolution = sr.GetBoolean();
        if (root.TryGetProperty("emuVolume", out var ev)) cfg.EmuVolume = ev.GetInt32();
        if (root.TryGetProperty("fullscreen", out var fs)) cfg.Fullscreen = fs.GetBoolean();
        if (root.TryGetProperty("fastBoot", out var fb)) cfg.FastBoot = fb.GetBoolean();
        if (root.TryGetProperty("cheats", out var ch)) cfg.Cheats = ch.GetBoolean();
        if (root.TryGetProperty("sharedMemoryCards", out var smc)) cfg.SharedMemoryCards = smc.GetBoolean();
        if (root.TryGetProperty("raUsername", out var rau)) cfg.RaUsername = rau.GetString() ?? "";
        if (root.TryGetProperty("raApiKey", out var rak)) cfg.RaApiKey = rak.GetString() ?? "";
        if (root.TryGetProperty("discordRpcEnabled", out var drpc)) cfg.DiscordRpcEnabled = drpc.GetBoolean();
        if (root.TryGetProperty("trophyPopupsEnabled", out var tpop)) cfg.TrophyPopupsEnabled = tpop.GetBoolean();
        if (root.TryGetProperty("clipRecorderEnabled", out var crec)) cfg.ClipRecorderEnabled = crec.GetBoolean();
        if (root.TryGetProperty("rewindEnabled", out var rw)) cfg.RewindEnabled = rw.GetBoolean();
        if (root.TryGetProperty("cloudSyncDir", out var csd)) cfg.CloudSyncDir = csd.GetString() ?? "";
        if (root.TryGetProperty("cloudAutoSync", out var cas)) cfg.CloudAutoSync = cas.GetBoolean();
        if (root.TryGetProperty("showUserSelectOnBoot", out var su)) cfg.ShowUserSelectOnBoot = su.GetBoolean();
        if (root.TryGetProperty("uiAudio", out var ua)) cfg.UiAudio = ua.GetBoolean();
        if (root.TryGetProperty("showShowcaseWhenEmpty", out var sc)) cfg.ShowShowcaseWhenEmpty = sc.GetBoolean();
        if (root.TryGetProperty("controllerLayout", out var cl)) cfg.ControllerLayout = cl.GetString() ?? "auto";
        if (root.TryGetProperty("swapConfirmCancel", out var sw)) cfg.SwapConfirmCancel = sw.GetBoolean();
        if (root.TryGetProperty("language", out var lg)) cfg.Language = lg.GetString() ?? "pt-BR";
        if (root.TryGetProperty("discordClientId", out var dcid)) cfg.DiscordClientId = (dcid.GetString() ?? "").Trim();
        if (root.TryGetProperty("obsGameCaptureMode", out var obsM)) cfg.ObsGameCaptureMode = obsM.GetBoolean();
        if (root.TryGetProperty("minimizeToTrayOnClose", out var mtt)) cfg.MinimizeToTrayOnClose = mtt.GetBoolean();
        if (root.TryGetProperty("autoUpdateCheck", out var auc)) cfg.AutoUpdateCheck = auc.GetBoolean();
        if (root.TryGetProperty("autoUpdateDownload", out var aud)) cfg.AutoUpdateDownload = aud.GetBoolean();
        if (root.TryGetProperty("autoUpdateInstall", out var aui)) cfg.AutoUpdateInstall = aui.GetBoolean();
        if (root.TryGetProperty("memcardSlot1Enable", out var m1e)) cfg.MemcardSlot1Enable = m1e.GetBoolean();
        if (root.TryGetProperty("memcardSlot2Enable", out var m2e)) cfg.MemcardSlot2Enable = m2e.GetBoolean();
        if (root.TryGetProperty("memcardSlot1", out var m1)) cfg.MemcardSlot1 = m1.GetString() ?? cfg.MemcardSlot1;
        if (root.TryGetProperty("memcardSlot2", out var m2)) cfg.MemcardSlot2 = m2.GetString() ?? cfg.MemcardSlot2;
        if (root.TryGetProperty("ps3Renderer", out var p3r)) cfg.Ps3Renderer = p3r.GetString() ?? "Vulkan";
        if (root.TryGetProperty("ps3ResolutionScale", out var p3s)) cfg.Ps3ResolutionScale = Math.Clamp(p3s.GetInt32(), 50, 400);
        if (root.TryGetProperty("ps3AspectRatio", out var p3ar)) cfg.Ps3AspectRatio = p3ar.GetString() ?? "16:9";
        if (root.TryGetProperty("ps3Anisotropy", out var p3an)) cfg.Ps3Anisotropy = Math.Clamp(p3an.GetInt32(), 0, 16);
        if (root.TryGetProperty("ps3Vsync", out var p3v)) cfg.Ps3Vsync = p3v.GetBoolean();
        if (root.TryGetProperty("ps3FrameLimit", out var p3fl)) cfg.Ps3FrameLimit = p3fl.GetString() ?? "Auto";
        if (root.TryGetProperty("ps3WriteColorBuffers", out var p3wcb)) cfg.Ps3WriteColorBuffers = p3wcb.GetBoolean();
        if (root.TryGetProperty("ps3ReadColorBuffers", out var p3rcb)) cfg.Ps3ReadColorBuffers = p3rcb.GetBoolean();
        if (root.TryGetProperty("ps3StrictRendering", out var p3sr)) cfg.Ps3StrictRendering = p3sr.GetBoolean();
        if (root.TryGetProperty("ps3ShaderMode", out var p3sm)) cfg.Ps3ShaderMode = p3sm.GetString() ?? "Async Shader Recompiler";
        if (root.TryGetProperty("ps3SpuBlockSize", out var p3sb)) cfg.Ps3SpuBlockSize = p3sb.GetString() ?? "Safe";
        if (root.TryGetProperty("ps3SpuThreads", out var p3st)) cfg.Ps3SpuThreads = Math.Clamp(p3st.GetInt32(), 0, 6);
        if (root.TryGetProperty("ps3AudioVolume", out var p3av)) cfg.Ps3AudioVolume = Math.Clamp(p3av.GetInt32(), 0, 200);
        if (root.TryGetProperty("ps3TimeStretching", out var p3ts)) cfg.Ps3TimeStretching = p3ts.GetBoolean();
        if (root.TryGetProperty("ps3ConsoleLanguage", out var p3cl)) cfg.Ps3ConsoleLanguage = p3cl.GetString() ?? "Portuguese (Brazil)";
        if (root.TryGetProperty("ps3PadHandler", out var p3ph)) cfg.Ps3PadHandler = p3ph.GetString() ?? "XInput";
        if (root.TryGetProperty("ps3ShowFps", out var p3fps)) cfg.Ps3ShowFps = p3fps.GetBoolean();

        if (root.TryGetProperty("customization", out var cust) && cust.ValueKind == JsonValueKind.Object)
        {
            var c = cfg.Customization;
            if (cust.TryGetProperty("preset", out var p)) c.Preset = p.GetString() ?? c.Preset;
            if (cust.TryGetProperty("accentColor", out var ac)) c.AccentColor = ac.GetString() ?? c.AccentColor;
            if (cust.TryGetProperty("focusRingColor", out var fr)) c.FocusRingColor = fr.GetString() ?? c.FocusRingColor;
            if (cust.TryGetProperty("bgMode", out var bm)) c.BgMode = bm.GetString() ?? c.BgMode;
            if (cust.TryGetProperty("customWallpaper", out var cw)) c.CustomWallpaper = cw.GetString() ?? "";
            if (cust.TryGetProperty("avatarImage", out var ai)) c.AvatarImage = ai.GetString() ?? "";
            if (cust.TryGetProperty("avatarGradient", out var ag)) c.AvatarGradient = ag.GetString() ?? c.AvatarGradient;
            if (cust.TryGetProperty("tileScale", out var ts)) c.TileScale = ts.GetInt32();
            if (cust.TryGetProperty("glassBlur", out var gb)) c.GlassBlur = gb.GetInt32();
            if (cust.TryGetProperty("vignetteOpacity", out var vo)) c.VignetteOpacity = vo.GetInt32();
            if (cust.TryGetProperty("showWaves", out var swv)) c.ShowWaves = swv.GetBoolean();
            if (cust.TryGetProperty("showDust", out var sd)) c.ShowDust = sd.GetBoolean();
            if (cust.TryGetProperty("showTrophyWidget", out var stw)) c.ShowTrophyWidget = stw.GetBoolean();
            if (cust.TryGetProperty("showFooterHints", out var sfh)) c.ShowFooterHints = sfh.GetBoolean();
            if (cust.TryGetProperty("showBootSplash", out var sbs)) c.ShowBootSplash = sbs.GetBoolean();
            if (cust.TryGetProperty("ambientVolume", out var av)) c.AmbientVolume = av.GetInt32();
            if (cust.TryGetProperty("sfxVolume", out var sx)) c.SfxVolume = sx.GetInt32();
        }
    }

    private static Task<string> ShowStaFileDialogAsync(string mode)
    {
        var tcs = new TaskCompletionSource<string>();
        var t = new Thread(() =>
        {
            try
            {
                if (mode == "folder")
                {
                    using var dlg = new FolderBrowserDialog { Description = "Selecionar pasta" };
                    tcs.SetResult(dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedPath : "");
                }
                else
                {
                    using var dlg = new OpenFileDialog();
                    dlg.Filter = mode switch
                    {
                        "bios" => "BIOS PS2 (*.bin;*.rom;*.rom1;*.rom2;*.erom)|*.bin;*.rom;*.rom1;*.rom2;*.erom|Todos (*.*)|*.*",
                        "image" => "Imagens (*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.avif)|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.avif|Todos (*.*)|*.*",
                        "wallpaper" => "Papel de Parede (Foto, GIF ou Vídeo)|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.avif;*.mp4;*.webm;*.mkv;*.mov;*.m4v;*.ogv|Imagens (*.png;*.jpg;*.webp;*.gif)|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.avif|Vídeos (*.mp4;*.webm;*.mkv;*.mov)|*.mp4;*.webm;*.mkv;*.mov;*.m4v;*.ogv|Todos (*.*)|*.*",
                        "audio" => "Áudio Tema (*.mp3;*.ogg;*.wav;*.m4a;*.flac)|*.mp3;*.ogg;*.wav;*.m4a;*.flac|Todos (*.*)|*.*",
                        "video" => "Vídeo de Fundo (*.mp4;*.webm)|*.mp4;*.webm|Todos (*.*)|*.*",
                        "zip" => "Pacote de Texturas HD (*.zip)|*.zip|Todos (*.*)|*.*",
                        "ps3fw" => "Firmware Oficial PS3 (PS3UPDAT.PUP)|*.pup|Todos (*.*)|*.*",
                        "ps3pkg" => "Pacote de Jogo PS3 (*.pkg)|*.pkg|Todos (*.*)|*.*",
                        "ps3rap" => "Licença RAP PS3 (*.rap)|*.rap|Todos (*.*)|*.*",
                        "game" => "Jogos PS2 (*.iso;*.elf;*.bin;*.chd;*.cso)|*.iso;*.elf;*.bin;*.chd;*.cso|Todos (*.*)|*.*",
                        _ => "Todos os arquivos (*.*)|*.*",
                    };
                    tcs.SetResult(dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : "");
                }
            }
            catch { tcs.SetResult(""); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        return tcs.Task;
    }

    private static async Task<string> ReadBodyStringAsync(HttpListenerRequest req)
    {
        using var sr = new StreamReader(req.InputStream, Encoding.UTF8);
        return await sr.ReadToEndAsync();
    }

    private static async Task<JsonDocument> ReadJsonDocAsync(HttpListenerRequest req)
    {
        string s = await ReadBodyStringAsync(req);
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(s) ? "{}" : s);
    }

    private static async Task SendJsonAsync(HttpListenerResponse res, int status, object payload)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, PCS5Storage.JsonOpts));
        res.StatusCode = status;
        res.ContentType = "application/json; charset=utf-8";
        res.ContentLength64 = bytes.Length;
        await res.OutputStream.WriteAsync(bytes);
        res.Close();
    }

    private static async Task ServeFileAsync(HttpListenerRequest req, HttpListenerResponse res, string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        res.ContentType = ext switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            ".avif" => "image/avif",
            ".svg" => "image/svg+xml",
            ".mp4" or ".m4v" => "video/mp4",
            ".webm" => "video/webm",
            ".mkv" => "video/x-matroska",
            ".mov" => "video/quicktime",
            ".ogv" => "video/ogg",
            ".mp3" => "audio/mpeg",
            ".ogg" => "audio/ogg",
            ".wav" => "audio/wav",
            ".m4a" => "audio/mp4",
            ".flac" => "audio/flac",
            _ => "application/octet-stream",
        };
        res.AddHeader("Accept-Ranges", "bytes");
        if (ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".svg")
            res.AddHeader("Cache-Control", "public, max-age=3600");
        else if (ext is ".html" or ".css" or ".js")
            res.AddHeader("Cache-Control", "no-cache");

        var fi = new FileInfo(filePath);
        long total = fi.Length;
        string? rangeHeader = req.Headers["Range"];
        if (!string.IsNullOrEmpty(rangeHeader) && rangeHeader.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase) && total > 0)
        {
            string[] parts = rangeHeader["bytes=".Length..].Split('-');
            long start = long.TryParse(parts[0], out long s) ? s : 0;
            long end = parts.Length > 1 && long.TryParse(parts[1], out long e) ? e : Math.Min(start + 2 * 1024 * 1024 - 1, total - 1);
            start = Math.Clamp(start, 0, total - 1);
            end = Math.Clamp(end, start, total - 1);
            long len = end - start + 1;

            res.StatusCode = 206;
            res.AddHeader("Content-Range", $"bytes {start}-{end}/{total}");
            res.ContentLength64 = len;
            await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            fs.Seek(start, SeekOrigin.Begin);
            byte[] buf = new byte[Math.Min(len, 65536)];
            long remaining = len;
            while (remaining > 0)
            {
                int read = await fs.ReadAsync(buf.AsMemory(0, (int)Math.Min(buf.Length, remaining)));
                if (read <= 0) break;
                await res.OutputStream.WriteAsync(buf.AsMemory(0, read));
                remaining -= read;
            }
            res.Close();
            return;
        }

        res.StatusCode = 200;
        res.ContentLength64 = total;
        await using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            await fs.CopyToAsync(res.OutputStream);
        }
        res.Close();
    }

    private void EnsureUsersInitialized(PCS5ConfigData cfg)
    {
        if (cfg.Users.Count > 0) return;
        cfg.ActiveUserId = "default";
        cfg.Users.Add(new UserAccountEntry
        {
            Id = "default",
            DisplayName = string.IsNullOrWhiteSpace(cfg.Profile.DisplayName) ? cfg.Username : cfg.Profile.DisplayName,
            AvatarImage = cfg.Customization.AvatarImage,
            AvatarGradient = cfg.Customization.AvatarGradient,
            MemcardSlot1 = cfg.MemcardSlot1,
            Favorites = new List<string>(cfg.Favorites),
            PlayTimes = new Dictionary<string, int>(cfg.PlayTimes),
            RecentGames = new List<RecentGameEntry>(cfg.RecentGames),
            Profile = cfg.Profile,
        });
        _storage.SaveConfig(cfg);
    }

    private static T CloneJson<T>(T value)
    {
        string raw = JsonSerializer.Serialize(value, PCS5Storage.JsonOpts);
        return JsonSerializer.Deserialize<T>(raw, PCS5Storage.JsonOpts)!;
    }

    private static async Task EnsureMemcardFileExistsAsync(string memcardsDir, string mcdName)
    {
        Directory.CreateDirectory(memcardsDir);
        string mcdPath = Path.Combine(memcardsDir, mcdName);
        if (!File.Exists(mcdPath))
        {
            byte[] blank = new byte[8 * 1024 * 1024];
            Array.Fill(blank, (byte)0xFF);
            await File.WriteAllBytesAsync(mcdPath, blank);
        }
    }

    private static (string preset, string primary, string accent, string grad, string deco, string nameStyle, string effect) GetProfilePresetPalette(string key, int idx)
    {
        return key switch
        {
            "sakura" => ("crimson-ds", "#260f1c", "#f472b6", "linear-gradient(135deg, #2a0f1f 0%, #f472b6 100%)", "sakura", "sakura", "sakura"),
            "gold" => ("obsidian-gold", "#1b140a", "#facc15", "linear-gradient(135deg, #1c160c 0%, #facc15 100%)", "gold-aura", "gold", "ps5-dust"),
            "emerald" => ("emerald-pulse", "#071d15", "#34d399", "linear-gradient(135deg, #072219 0%, #34d399 100%)", "emerald-plasma", "cyber", "matrix"),
            "violet" => ("violet-neon", "#170e2e", "#a855f7", "linear-gradient(135deg, #1b1033 0%, #a855f7 100%)", "glitch", "cyber", "cyber-rain"),
            _ => (idx % 4) switch
            {
                1 => ("crimson-ds", "#260f1c", "#f472b6", "linear-gradient(135deg, #ec4899 0%, #8b5cf6 100%)", "sakura", "sakura", "sakura"),
                2 => ("obsidian-gold", "#1b140a", "#facc15", "linear-gradient(135deg, #f59e0b 0%, #ef4444 100%)", "gold-aura", "gold", "ps5-dust"),
                3 => ("emerald-pulse", "#071d15", "#34d399", "linear-gradient(135deg, #10b981 0%, #06b6d4 100%)", "emerald-plasma", "neon", "stars"),
                _ => ("ps5-classic", "#0f172a", "#38bdf8", "linear-gradient(135deg, #0070d1 0%, #38bdf8 100%)", "ps5-ring", "neon", "ps5-dust"),
            }
        };
    }

    private static UserSettingsSnapshot CaptureSettingsSnapshot(PCS5ConfigData cfg) => new()
    {
        HasSnapshot = true,
        Language = cfg.Language,
        Renderer = cfg.Renderer,
        Upscale = cfg.Upscale,
        Widescreen = cfg.Widescreen,
        LinearFilter = cfg.LinearFilter,
        FrameLimiter = cfg.FrameLimiter,
        SpeedMultiplier = cfg.SpeedMultiplier,
        Vsync = cfg.Vsync,
        Anisotropy = cfg.Anisotropy,
        NoInterlacing = cfg.NoInterlacing,
        ShowFps = cfg.ShowFps,
        ShowResolution = cfg.ShowResolution,
        EmuVolume = cfg.EmuVolume,
        FastBoot = cfg.FastBoot,
        Cheats = cfg.Cheats,
        UiAudio = cfg.UiAudio,
        ObsGameCaptureMode = cfg.ObsGameCaptureMode,
        RewindEnabled = cfg.RewindEnabled,
        ControllerLayout = cfg.ControllerLayout,
        SwapConfirmCancel = cfg.SwapConfirmCancel,
        PerformanceProfile = cfg.PerformanceProfile,
        RaUsername = cfg.RaUsername,
        RaToken = cfg.RaToken,
        RaApiKey = cfg.RaApiKey,
        RaScore = cfg.RaScore,
        RaSoftcoreScore = cfg.RaSoftcoreScore,
        Ps3Renderer = cfg.Ps3Renderer,
        Ps3ResolutionScale = cfg.Ps3ResolutionScale,
        Ps3AspectRatio = cfg.Ps3AspectRatio,
        Ps3Anisotropy = cfg.Ps3Anisotropy,
        Ps3Vsync = cfg.Ps3Vsync,
        Ps3FrameLimit = cfg.Ps3FrameLimit,
        Ps3WriteColorBuffers = cfg.Ps3WriteColorBuffers,
        Ps3ReadColorBuffers = cfg.Ps3ReadColorBuffers,
        Ps3StrictRendering = cfg.Ps3StrictRendering,
        Ps3ShaderMode = cfg.Ps3ShaderMode,
        Ps3SpuBlockSize = cfg.Ps3SpuBlockSize,
        Ps3SpuThreads = cfg.Ps3SpuThreads,
        Ps3AudioVolume = cfg.Ps3AudioVolume,
        Ps3TimeStretching = cfg.Ps3TimeStretching,
        Ps3ConsoleLanguage = cfg.Ps3ConsoleLanguage,
        Ps3PadHandler = cfg.Ps3PadHandler,
        Ps3ShowFps = cfg.Ps3ShowFps,
        Customization = CloneJson(cfg.Customization),
        ActivityCards = CloneJson(cfg.ActivityCards),
    };

    private static void SaveActiveUserSnapshot(PCS5ConfigData cfg)
    {
        var cur = cfg.Users.FirstOrDefault(u => u.Id == cfg.ActiveUserId);
        if (cur == null) return;
        cur.DisplayName = string.IsNullOrWhiteSpace(cfg.Profile.DisplayName) ? cfg.Username : cfg.Profile.DisplayName;
        cur.AvatarImage = cfg.Customization.AvatarImage;
        cur.AvatarGradient = cfg.Customization.AvatarGradient;
        cur.MemcardSlot1 = cfg.MemcardSlot1;
        cur.Favorites = new List<string>(cfg.Favorites);
        cur.PlayTimes = new Dictionary<string, int>(cfg.PlayTimes);
        cur.RecentGames = CloneJson(cfg.RecentGames);
        cur.Profile = CloneJson(cfg.Profile);
        cur.Settings = CaptureSettingsSnapshot(cfg);
    }

    private void ApplyUserToConfig(PCS5ConfigData cfg, UserAccountEntry user)
    {
        cfg.ActiveUserId = user.Id;
        cfg.Username = user.DisplayName;
        cfg.MemcardSlot1 = user.MemcardSlot1;
        cfg.Favorites = new List<string>(user.Favorites);
        cfg.PlayTimes = new Dictionary<string, int>(user.PlayTimes);
        cfg.RecentGames = CloneJson(user.RecentGames);
        cfg.Profile = CloneJson(user.Profile);

        if (user.Settings != null && user.Settings.HasSnapshot)
        {
            var s = user.Settings;
            cfg.Language = s.Language;
            cfg.Renderer = s.Renderer;
            cfg.Upscale = s.Upscale;
            cfg.Widescreen = s.Widescreen;
            cfg.LinearFilter = s.LinearFilter;
            cfg.FrameLimiter = s.FrameLimiter;
            cfg.SpeedMultiplier = s.SpeedMultiplier;
            cfg.Vsync = s.Vsync;
            cfg.Anisotropy = s.Anisotropy;
            cfg.NoInterlacing = s.NoInterlacing;
            cfg.ShowFps = s.ShowFps;
            cfg.ShowResolution = s.ShowResolution;
            cfg.EmuVolume = s.EmuVolume;
            cfg.FastBoot = s.FastBoot;
            cfg.Cheats = s.Cheats;
            cfg.UiAudio = s.UiAudio;
            cfg.ObsGameCaptureMode = s.ObsGameCaptureMode;
            cfg.RewindEnabled = s.RewindEnabled;
            cfg.ControllerLayout = s.ControllerLayout;
            cfg.SwapConfirmCancel = s.SwapConfirmCancel;
            cfg.PerformanceProfile = s.PerformanceProfile;
            cfg.RaUsername = s.RaUsername;
            cfg.RaToken = s.RaToken;
            cfg.RaApiKey = s.RaApiKey;
            cfg.RaScore = s.RaScore;
            cfg.RaSoftcoreScore = s.RaSoftcoreScore;
            cfg.Ps3Renderer = string.IsNullOrWhiteSpace(s.Ps3Renderer) ? "Vulkan" : s.Ps3Renderer;
            cfg.Ps3ResolutionScale = s.Ps3ResolutionScale > 0 ? s.Ps3ResolutionScale : 150;
            cfg.Ps3AspectRatio = string.IsNullOrWhiteSpace(s.Ps3AspectRatio) ? "16:9" : s.Ps3AspectRatio;
            cfg.Ps3Anisotropy = s.Ps3Anisotropy;
            cfg.Ps3Vsync = s.Ps3Vsync;
            cfg.Ps3FrameLimit = string.IsNullOrWhiteSpace(s.Ps3FrameLimit) ? "Auto" : s.Ps3FrameLimit;
            cfg.Ps3WriteColorBuffers = s.Ps3WriteColorBuffers;
            cfg.Ps3ReadColorBuffers = s.Ps3ReadColorBuffers;
            cfg.Ps3StrictRendering = s.Ps3StrictRendering;
            cfg.Ps3ShaderMode = string.IsNullOrWhiteSpace(s.Ps3ShaderMode) ? "Async Shader Recompiler" : s.Ps3ShaderMode;
            cfg.Ps3SpuBlockSize = string.IsNullOrWhiteSpace(s.Ps3SpuBlockSize) ? "Safe" : s.Ps3SpuBlockSize;
            cfg.Ps3SpuThreads = s.Ps3SpuThreads;
            cfg.Ps3AudioVolume = s.Ps3AudioVolume > 0 ? s.Ps3AudioVolume : 100;
            cfg.Ps3TimeStretching = s.Ps3TimeStretching;
            cfg.Ps3ConsoleLanguage = string.IsNullOrWhiteSpace(s.Ps3ConsoleLanguage) ? "Portuguese (Brazil)" : s.Ps3ConsoleLanguage;
            cfg.Ps3PadHandler = string.IsNullOrWhiteSpace(s.Ps3PadHandler) ? "XInput" : s.Ps3PadHandler;
            cfg.Ps3ShowFps = s.Ps3ShowFps;
            cfg.Customization = CloneJson(s.Customization);
            cfg.ActivityCards = CloneJson(s.ActivityCards);
        }

        cfg.Customization.AvatarImage = user.AvatarImage;
        cfg.Customization.AvatarGradient = user.AvatarGradient;

        _pcsx2.ApplyIniKey("MemoryCards", "Slot1_Filename", user.MemcardSlot1);
        _pcsx2.ApplyIniKey("EmuCore/GS", "upscale_multiplier", cfg.Upscale.ToString());
        _pcsx2.ApplyIniKey("EmuCore/GS", "AspectRatio", cfg.Widescreen ? "16:9" : "4:3");
        _pcsx2.ApplyIniKey("EmuCore", "EnableCheats", cfg.Cheats ? "true" : "false");
    }

    private async Task<object> BuildGameTrophiesAsync(PCS5ConfigData cfg, string serial, string title)
    {
        var list = new List<Dictionary<string, object>>();
        string source = "retroachievements";

        // 1. Check real native PlayStation 3 Trophy set first if this title has PS3 TROPCONF.SFM
        var ps3Trophies = _rpcs3.ReadPs3Trophies(title);
        if (ps3Trophies.Count > 0)
        {
            list.AddRange(ps3Trophies);
            source = "ps3-native";
        }

        // 2. Otherwise load real RetroAchievements (PS2) + real Platinum Mastery trophy
        bool raHasApiKey = !string.IsNullOrWhiteSpace(cfg.RaUsername) && !string.IsNullOrWhiteSpace(cfg.RaApiKey);
        bool raConnected = !string.IsNullOrWhiteSpace(cfg.RaUsername) && (raHasApiKey || !string.IsNullOrWhiteSpace(cfg.RaToken));
        if (list.Count == 0 && raHasApiKey)
        {
            try
            {
                string sumUrl = $"https://retroachievements.org/API/API_GetUserSummary.php?u={Uri.EscapeDataString(cfg.RaUsername)}&y={Uri.EscapeDataString(cfg.RaApiKey)}&g=25&a=30";
                using var resp = await _http.GetAsync(sumUrl);
                if (resp.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                    if (doc.RootElement.TryGetProperty("RecentlyPlayed", out var rp) && rp.ValueKind == JsonValueKind.Array)
                    {
                        int? matchedGameId = null;
                        foreach (var g in rp.EnumerateArray())
                        {
                            string gt = g.TryGetProperty("Title", out var tp) ? (tp.GetString() ?? "") : "";
                            if (gt.Contains(title, StringComparison.OrdinalIgnoreCase) || title.Contains(gt, StringComparison.OrdinalIgnoreCase))
                            {
                                if (g.TryGetProperty("GameID", out var gid) && gid.ValueKind == JsonValueKind.Number)
                                {
                                    matchedGameId = gid.GetInt32();
                                    break;
                                }
                            }
                        }
                        if (matchedGameId.HasValue)
                        {
                            string gpUrl = $"https://retroachievements.org/API/API_GetGameInfoAndUserProgress.php?u={Uri.EscapeDataString(cfg.RaUsername)}&y={Uri.EscapeDataString(cfg.RaApiKey)}&g={matchedGameId.Value}";
                            using var gResp = await _http.GetAsync(gpUrl);
                            if (gResp.IsSuccessStatusCode)
                            {
                                using var gDoc = JsonDocument.Parse(await gResp.Content.ReadAsStringAsync());
                                if (gDoc.RootElement.TryGetProperty("Achievements", out var achs) && achs.ValueKind == JsonValueKind.Object)
                                {
                                    int raTotal = 0;
                                    int raEarned = 0;
                                    foreach (var prop in achs.EnumerateObject())
                                    {
                                        var a = prop.Value;
                                        int pts = a.TryGetProperty("Points", out var pp) && pp.ValueKind == JsonValueKind.Number ? pp.GetInt32() : 10;
                                        string earnedAt = a.TryGetProperty("DateEarnedHardcore", out var deh) && !string.IsNullOrEmpty(deh.GetString())
                                            ? (deh.GetString() ?? "")
                                            : (a.TryGetProperty("DateEarned", out var de) ? (de.GetString() ?? "") : "");
                                        string badge = a.TryGetProperty("BadgeName", out var bn) ? (bn.GetString() ?? "") : "";
                                        bool earned = !string.IsNullOrEmpty(earnedAt);
                                        raTotal++;
                                        if (earned) raEarned++;
                                        list.Add(new Dictionary<string, object>
                                        {
                                            ["id"] = prop.Name,
                                            ["title"] = a.TryGetProperty("Title", out var tt) ? (tt.GetString() ?? "") : "",
                                            ["description"] = a.TryGetProperty("Description", out var dd) ? (dd.GetString() ?? "") : "",
                                            ["points"] = pts,
                                            ["tier"] = pts >= 50 ? "gold" : pts >= 25 ? "silver" : "bronze",
                                            ["earned"] = earned,
                                            ["earnedAt"] = earnedAt,
                                            ["badgeUrl"] = string.IsNullOrEmpty(badge) ? "" : $"https://media.retroachievements.org/Badge/{badge}{(earned ? "" : "_lock")}.png",
                                        });
                                    }
                                    // Real Platinum Trophy: unlocked automatically when 100% Mastery is achieved on RetroAchievements!
                                    if (raTotal > 0)
                                    {
                                        bool platEarned = raEarned == raTotal;
                                        list.Insert(0, new Dictionary<string, object>
                                        {
                                            ["id"] = $"ra-platinum-{matchedGameId.Value}",
                                            ["title"] = $"Platina • {title}",
                                            ["description"] = $"Desbloqueie todos os {raTotal} troféus oficiais do RetroAchievements em {title} (100% Mastery).",
                                            ["points"] = 100,
                                            ["tier"] = "platinum",
                                            ["earned"] = platEarned,
                                            ["earnedAt"] = platEarned ? "100% Mastery" : "",
                                            ["badgeUrl"] = "",
                                        });
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        int earnedCount = list.Count(x => x.TryGetValue("earned", out var ev) && ev is bool b && b);
        int platinumCount = list.Count(x => x.TryGetValue("tier", out var tv) && Equals(tv, "platinum") && x.TryGetValue("earned", out var ev) && ev is bool b && b);
        return new
        {
            ok = true,
            serial,
            title,
            source,
            raConnected,
            earnedCount,
            platinumCount,
            totalCount = list.Count,
            percent = list.Count > 0 ? (int)Math.Round(earnedCount * 100.0 / list.Count) : 0,
            items = list,
        };
    }

    private List<(string name, string rawUrl, string htmlUrl)>? _cachedPcsx2Patches;

    private async Task<List<(string name, string rawUrl, string htmlUrl)>> GetCachedPcsx2PatchesListAsync()
    {
        if (_cachedPcsx2Patches != null && _cachedPcsx2Patches.Count > 0) return _cachedPcsx2Patches;
        var list = new List<(string name, string rawUrl, string htmlUrl)>();
        try
        {
            using var reqMsg = new System.Net.Http.HttpRequestMessage(
                System.Net.Http.HttpMethod.Get,
                "https://api.github.com/repos/PCSX2/pcsx2_patches/git/trees/main?recursive=1");
            reqMsg.Headers.UserAgent.ParseAdd("PCS5-Store/2.0");
            using var resp = await _http.SendAsync(reqMsg);
            if (resp.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                if (doc.RootElement.TryGetProperty("tree", out var tree) && tree.ValueKind == JsonValueKind.Array)
                {
                    foreach (var node in tree.EnumerateArray())
                    {
                        string p = node.TryGetProperty("path", out var pp) ? (pp.GetString() ?? "") : "";
                        if (!p.EndsWith(".pnach", StringComparison.OrdinalIgnoreCase)) continue;
                        string name = Path.GetFileName(p);
                        list.Add((
                            name,
                            $"https://raw.githubusercontent.com/PCSX2/pcsx2_patches/main/{p}",
                            $"https://github.com/PCSX2/pcsx2_patches/blob/main/{p}"
                        ));
                    }
                }
            }
        }
        catch { }
        if (list.Count > 0) _cachedPcsx2Patches = list;
        return list;
    }

    public void Dispose()
    {
        FlushSessionPlaytime();
        try { _cts?.Cancel(); } catch { }
        try { _cts?.Dispose(); } catch { }
        try { _listener.Stop(); _listener.Close(); } catch { }
        try { _discord.Dispose(); } catch { }
        try { _trophies.Dispose(); } catch { }
        try { _clipRecorder.Dispose(); } catch { }
        try { _remotePlay.Dispose(); } catch { }
        try { _netplay.Dispose(); } catch { }
        try { _enhancements.Dispose(); } catch { }
        try { _updater.Dispose(); } catch { }
        try { _chd.Dispose(); } catch { }
        try { _storage.Dispose(); } catch { }
        try { _http.Dispose(); } catch { }
    }
}










