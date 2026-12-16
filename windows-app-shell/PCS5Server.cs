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
    private readonly int _port;
    private readonly string _publicDir;
    private readonly PCS5Storage _storage;
    private readonly PS2System _native;
    private readonly Lrps2Engine _lrps2;
    private IEmulatorEngine _active;
    private readonly object _engineGate = new();
    private readonly HttpListener _listener = new();
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;

    public string BaseUrl => $"http://127.0.0.1:{_port}";

    public PCS5Server(int port, string repoRoot, PS2System native, Lrps2Engine lrps2)
    {
        _port = port;
        _publicDir = Path.Combine(repoRoot, "web-ps5-ui", "public");
        _storage = new PCS5Storage(repoRoot);
        _native = native;
        _lrps2 = lrps2;
        _active = _native;

        var cfg = _storage.LoadConfig();
        ConfigureEngines(cfg);
    }

    private void ConfigureEngines(PCS5ConfigData cfg)
    {
        _native.Configure(cfg.SavestatesDir, cfg.Upscale, cfg.FrameLimiter, cfg.SpeedMultiplier);
        _lrps2.Configure(cfg.SavestatesDir, cfg.Upscale, cfg.FrameLimiter, cfg.SpeedMultiplier);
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
        _listener.Prefixes.Add($"{BaseUrl}/");
        _listener.Start();
        _cts = new CancellationTokenSource();
        _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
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
                int w, h; byte[] rgba;
                lock (_engineGate) { (w, h, rgba) = _active.SnapshotFramebuffer(); }
                byte[] payload = new byte[8 + rgba.Length];
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(0, 4), w);
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4, 4), h);
                Buffer.BlockCopy(rgba, 0, payload, 8, rgba.Length);
                res.StatusCode = 200;
                res.ContentType = "application/octet-stream";
                res.ContentLength64 = payload.Length;
                await res.OutputStream.WriteAsync(payload);
                res.Close();
                return;
            }

            if (path == "/api/emu/status" && req.HttpMethod == "GET")
            {
                TelemetrySnapshot snap;
                lock (_engineGate) { snap = _active.GetTelemetrySnapshot(); }
                await SendJsonAsync(res, 200, snap);
                return;
            }

            if (path == "/api/emu/input" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                var root = doc.RootElement;
                ushort mask = root.TryGetProperty("buttons", out var bProp) ? (ushort)bProp.GetInt32() : (ushort)0;
                byte lx = root.TryGetProperty("lx", out var lxP) ? (byte)lxP.GetInt32() : (byte)128;
                byte ly = root.TryGetProperty("ly", out var lyP) ? (byte)lyP.GetInt32() : (byte)128;
                byte rx = root.TryGetProperty("rx", out var rxP) ? (byte)rxP.GetInt32() : (byte)128;
                byte ry = root.TryGetProperty("ry", out var ryP) ? (byte)ryP.GetInt32() : (byte)128;
                lock (_engineGate) { _active.SetPadState(mask, lx, ly, rx, ry); }
                await SendJsonAsync(res, 200, new { ok = true });
                return;
            }

            if (path == "/api/emu/pause" && req.HttpMethod == "POST") { lock (_engineGate) { _active.Pause(); } await SendJsonAsync(res, 200, new { ok = true, paused = true }); return; }
            if (path == "/api/emu/resume" && req.HttpMethod == "POST") { lock (_engineGate) { _active.Resume(); } await SendJsonAsync(res, 200, new { ok = true, paused = false }); return; }
            if (path == "/api/emu/reset" && req.HttpMethod == "POST") { lock (_engineGate) { _active.Reset(); } await SendJsonAsync(res, 200, new { ok = true }); return; }
            if (path is "/api/emu/stop" or "/api/game/stop" && req.HttpMethod == "POST") { lock (_engineGate) { _active.Stop(); } await SendJsonAsync(res, 200, new { ok = true }); return; }

            if (path == "/api/emu/screenshot" && req.HttpMethod == "POST")
            {
                var cfg = _storage.LoadConfig();
                Directory.CreateDirectory(cfg.SnapshotsDir);
                string serial;
                byte[] png;
                lock (_engineGate)
                {
                    serial = string.IsNullOrEmpty(_active.ActiveSerial) ? "PCS5" : _active.ActiveSerial;
                    png = _active.ExportPng();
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

            if (path == "/api/config" && req.HttpMethod == "POST")
            {
                string bodyStr = await ReadBodyStringAsync(req);
                PCS5ConfigData cfg;
                lock (_engineGate)
                {
                    cfg = _storage.LoadConfig();
                    ApplyConfigPatch(cfg, bodyStr);
                    _storage.SaveConfig(cfg);
                    ConfigureEngines(cfg);
                }
                await SendJsonAsync(res, 200, cfg);
                return;
            }

            if (path == "/api/games" && req.HttpMethod == "GET")
            {
                var cfg = _storage.LoadConfig();
                var games = _storage.ScanGames(cfg);
                await SendJsonAsync(res, 200, new { games, hasLocalGames = games.Count > 1, coreReady = true, pcsx2Ready = _lrps2.IsAvailable });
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
                int? loadSlot = root.TryGetProperty("loadSlot", out var lP) && lP.ValueKind == JsonValueKind.Number ? lP.GetInt32() : null;

                (bool ok, string error) result;
                lock (_engineGate) { result = LaunchTitle(mode, gamePath, title, loadSlot); }
                await SendJsonAsync(res, result.ok ? 200 : 400, new { result.ok, result.error });
                return;
            }

            if (path == "/api/game/active" && req.HttpMethod == "GET")
            {
                TelemetrySnapshot snap;
                lock (_engineGate) { snap = _active.GetTelemetrySnapshot(); }
                await SendJsonAsync(res, 200, new
                {
                    running = snap.Running,
                    paused = snap.Paused,
                    pineConnected = snap.Running, // Native direct link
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
                        if (File.Exists(f))
                        {
                            var fi = new FileInfo(f);
                            slots.Add(new { slot = s, fileName = fi.Name, sizeBytes = fi.Length, modifiedAt = fi.LastWriteTimeUtc.ToString("O") });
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
                lock (_engineGate) { result = _active.SaveState(slot); }
                await SendJsonAsync(res, result.ok ? 200 : 400, new { ok = result.ok, slot, path = result.outPath, error = result.error });
                return;
            }

            if (path == "/api/game/loadstate" && req.HttpMethod == "POST")
            {
                using var doc = await ReadJsonDocAsync(req);
                int slot = doc.RootElement.TryGetProperty("slot", out var sP) ? Math.Clamp(sP.GetInt32(), 0, 9) : 0;
                (bool ok, string error) result;
                lock (_engineGate) { result = _active.LoadState(slot); }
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
                        case "fidelity": cfg.Upscale = 4; cfg.Widescreen = true; cfg.LinearFilter = true; cfg.SpeedMultiplier = 1.0; break;
                        case "balanced": cfg.Upscale = 2; cfg.Widescreen = true; cfg.LinearFilter = true; cfg.SpeedMultiplier = 1.0; break;
                        case "performance": cfg.Upscale = 1; cfg.Widescreen = true; cfg.LinearFilter = false; cfg.SpeedMultiplier = 1.0; break;
                        case "classic": cfg.Upscale = 1; cfg.Widescreen = false; cfg.LinearFilter = false; cfg.SpeedMultiplier = 1.0; break;
                    }
                    _storage.SaveConfig(cfg);
                    ConfigureEngines(cfg);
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
                    if (ovEl.TryGetProperty("profile", out var pr)) cur.Profile = pr.GetString();
                    if (ovEl.TryGetProperty("upscale", out var up)) cur.Upscale = up.ValueKind == JsonValueKind.Number ? up.GetInt32() : null;
                    if (ovEl.TryGetProperty("renderer", out var rd)) cur.Renderer = rd.GetString();
                    if (ovEl.TryGetProperty("widescreen", out var ws)) cur.Widescreen = ws.ValueKind is JsonValueKind.True or JsonValueKind.False ? ws.GetBoolean() : null;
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
                var result = LaunchTitle("default", picked, Path.GetFileNameWithoutExtension(picked), null);
                await SendJsonAsync(res, result.ok ? 200 : 400, new { result.ok, result.error, pickedPath = picked });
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
                _storage.ScanGames(cfg);
                await SendJsonAsync(res, 200, new { ok = true, queued = 0 });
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
                if (string.IsNullOrEmpty(file) || !File.Exists(file))
                {
                    res.StatusCode = 404;
                    res.Close();
                    return;
                }
                await ServeFileAsync(res, file);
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
            await ServeFileAsync(res, fullStatic);
        }
        catch (Exception ex)
        {
            try { await SendJsonAsync(res, 500, new { error = ex.Message }); } catch { }
        }
    }

    private (bool ok, string error) LaunchTitle(string mode, string gamePath, string title, int? loadSlot)
    {
        var cfg = _storage.LoadConfig();
        ConfigureEngines(cfg);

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
        string resolvedLrps2Bios = "";
        if (usingLrps2)
        {
            var bios = Lrps2BiosSetup.EnsureBios(_lrps2.SystemDir, cfg.BiosDir, cfg.BiosFile);
            if (!bios.ok)
                return (false, bios.error);
            resolvedLrps2Bios = bios.resolvedBiosPath;
        }

        // Preflight passed: stop the other engine before switching.
        if (!ReferenceEquals(engine, _native) && _native.IsRunning)
            _native.Stop();
        if (!ReferenceEquals(engine, _lrps2) && _lrps2.IsRunning)
        {
            try { _lrps2.Stop(); }
            catch (Exception ex) { return (false, ex.Message); }
        }

        (bool ok, string error) res;
        if (mode == "bios")
        {
            if (usingLrps2)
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
        else if (gamePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase))
        {
            if (usingLrps2)
            {
                // Lrps2Engine.BootIso arg2 is forcedSerial (optional); do not pass a BIOS path as serial.
                res = _lrps2.BootIso(gamePath, null, title);
            }
            else
            {
                // Native PS2System.BootIso arg2 is biosPath.
                string? biosPath = !string.IsNullOrEmpty(cfg.BiosFile) ? Path.Combine(cfg.BiosDir, cfg.BiosFile) : null;
                res = _native.BootIso(gamePath, biosPath, title);
            }
        }
        else
        {
            return (false, "Formato não suportado. Use Demo MIPS R5900, .ELF ou .ISO.");
        }

        if (res.ok)
        {
            _active = engine;
            if (loadSlot.HasValue) _active.LoadState(loadSlot.Value);
            RecordRecentLaunch(cfg);
        }
        return res;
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
        dynamic bios = _storage.ScanBios(cfg.BiosDir);
        var games = _storage.ScanGames(cfg);
        bool hasBios = bios.validCount > 0;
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
            activeEngine = ReferenceEquals(_active, _lrps2) ? "lrps2" : "native",
        };
    }
    private object BuildSystemStats(PCS5ConfigData cfg)
    {
        var games = _storage.ScanGames(cfg);
        dynamic mcds = _storage.ListMemcards(cfg);
        dynamic caps = _storage.ListCaptures(cfg);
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
            memcardsCount = mcds.cards.Count,
            savestatesCount = savesCount,
            capturesCount = caps.items.Count,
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
        if (root.TryGetProperty("isoDirs", out var dirs) && dirs.ValueKind == JsonValueKind.Array)
            cfg.IsoDirs = dirs.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        if (root.TryGetProperty("excludedPaths", out var ex) && ex.ValueKind == JsonValueKind.Array)
            cfg.ExcludedPaths = ex.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        if (root.TryGetProperty("biosDir", out var bd)) cfg.BiosDir = bd.GetString() ?? cfg.BiosDir;
        if (root.TryGetProperty("biosFile", out var bf)) cfg.BiosFile = bf.GetString() ?? "";
        if (root.TryGetProperty("coversDir", out var cd)) cfg.CoversDir = cd.GetString() ?? cfg.CoversDir;
        if (root.TryGetProperty("upscale", out var up)) cfg.Upscale = Math.Clamp(up.GetInt32(), 1, 4);
        if (root.TryGetProperty("widescreen", out var ws)) cfg.Widescreen = ws.GetBoolean();
        if (root.TryGetProperty("linearFilter", out var lf)) cfg.LinearFilter = lf.GetBoolean();
        if (root.TryGetProperty("frameLimiter", out var fl)) cfg.FrameLimiter = fl.GetBoolean();
        if (root.TryGetProperty("speedMultiplier", out var sm)) cfg.SpeedMultiplier = Math.Clamp(sm.GetDouble(), 0.25, 4.0);
        if (root.TryGetProperty("vsync", out var vs)) cfg.Vsync = vs.GetBoolean();
        if (root.TryGetProperty("showFps", out var sf)) cfg.ShowFps = sf.GetBoolean();
        if (root.TryGetProperty("showResolution", out var sr)) cfg.ShowResolution = sr.GetBoolean();
        if (root.TryGetProperty("emuVolume", out var ev)) cfg.EmuVolume = ev.GetInt32();
        if (root.TryGetProperty("fullscreen", out var fs)) cfg.Fullscreen = fs.GetBoolean();
        if (root.TryGetProperty("fastBoot", out var fb)) cfg.FastBoot = fb.GetBoolean();
        if (root.TryGetProperty("uiAudio", out var ua)) cfg.UiAudio = ua.GetBoolean();
        if (root.TryGetProperty("showShowcaseWhenEmpty", out var sc)) cfg.ShowShowcaseWhenEmpty = sc.GetBoolean();
        if (root.TryGetProperty("controllerLayout", out var cl)) cfg.ControllerLayout = cl.GetString() ?? "auto";
        if (root.TryGetProperty("swapConfirmCancel", out var sw)) cfg.SwapConfirmCancel = sw.GetBoolean();
        if (root.TryGetProperty("language", out var lg)) cfg.Language = lg.GetString() ?? "pt-BR";
        if (root.TryGetProperty("memcardSlot1Enable", out var m1e)) cfg.MemcardSlot1Enable = m1e.GetBoolean();
        if (root.TryGetProperty("memcardSlot2Enable", out var m2e)) cfg.MemcardSlot2Enable = m2e.GetBoolean();
        if (root.TryGetProperty("memcardSlot1", out var m1)) cfg.MemcardSlot1 = m1.GetString() ?? cfg.MemcardSlot1;
        if (root.TryGetProperty("memcardSlot2", out var m2)) cfg.MemcardSlot2 = m2.GetString() ?? cfg.MemcardSlot2;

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
                        "image" => "Imagens (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|Todos (*.*)|*.*",
                        "game" => "Jogos PS2 (*.iso;*.elf;*.bin)|*.iso;*.elf;*.bin|Todos (*.*)|*.*",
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

    private static async Task ServeFileAsync(HttpListenerResponse res, string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        res.StatusCode = 200;
        res.ContentType = ext switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            _ => "application/octet-stream",
        };
        byte[] bytes = await File.ReadAllBytesAsync(filePath);
        res.ContentLength64 = bytes.Length;
        await res.OutputStream.WriteAsync(bytes);
        res.Close();
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _listener.Stop(); _listener.Close(); } catch { }
    }
}










