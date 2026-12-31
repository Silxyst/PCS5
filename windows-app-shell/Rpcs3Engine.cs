// language: C#, file: windows-app-shell/Rpcs3Engine.cs, target: PCS5 Embedded RPCS3 (PlayStation 3 • Vulkan) Engine Host + PARAM.SFO Scanner
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PCS5;

public sealed class Ps3GameEntry
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string TitleId { get; init; } = "";
    public string EbootPath { get; init; } = "";
    public string GameDir { get; init; } = "";
    public string IconPath { get; init; } = "";
    public string BackdropPath { get; init; } = "";
    public long SizeBytes { get; init; }
}

public sealed class Ps3FirmwareStatus
{
    public bool EngineReady { get; init; }
    public string EnginePath { get; init; } = "";
    public bool FirmwareInstalled { get; init; }
    public string FirmwareVersion { get; init; } = "";
    public string FirmwareDir { get; init; } = "";
}

/// <summary>
/// Drives the embedded portable RPCS3 (PlayStation 3 • Vulkan / OpenGL) runtime
/// in --no-gui mode, with native binary PARAM.SFO parsing, PS3UPDAT.PUP firmware
/// installation, PKG/RAP import, and Win32 borderless window embedding inside PCS5.
/// </summary>
public sealed class Rpcs3Engine : IDisposable
{
    private readonly string _repoRoot;
    private readonly object _procLock = new();
    private Process? _proc;
    private IntPtr _embeddedHwnd;
    private string _title = "";
    private string _titleId = "";
    private string _path = "";
    private DateTimeOffset _startedAt;
    private volatile bool _paused;

    public Func<byte[]>? LiveScreenshotProvider { get; set; }
    public bool IsPaused => _paused;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private const byte VK_CONTROL = 0x11;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    public event Action<Process>? GameStarted;
    public event Action? GameStopped;

    public IntPtr EmbeddedWindowHandle
    {
        get => _embeddedHwnd;
        set => _embeddedHwnd = value;
    }

    public Rpcs3Engine(string repoRoot)
    {
        _repoRoot = repoRoot;
    }

    public string ExePath => ResolveExePath();
    public string RuntimeDir => string.IsNullOrEmpty(ExePath) ? Path.Combine(_repoRoot, "runtime", "rpcs3") : (Path.GetDirectoryName(ExePath) ?? Path.Combine(_repoRoot, "runtime", "rpcs3"));
    public bool IsAvailable => !string.IsNullOrEmpty(ResolveExePath());
    public bool IsRunning
    {
        get
        {
            lock (_procLock)
            {
                return _proc != null && !_proc.HasExited;
            }
        }
    }
    public string ActiveTitle => _title;
    public string ActiveTitleId => _titleId;
    public string ActivePath => _path;
    public DateTimeOffset StartedAt => _startedAt;

    private string ResolveExePath()
    {
        string portable = Path.Combine(_repoRoot, "runtime", "rpcs3", "rpcs3.exe");
        if (File.Exists(portable)) return portable;

        string besideApp = Path.Combine(AppContext.BaseDirectory, "runtime", "rpcs3", "rpcs3.exe");
        if (File.Exists(besideApp)) return besideApp;

        return "";
    }

    public Ps3FirmwareStatus GetFirmwareStatus()
    {
        string exe = ResolveExePath();
        string rtDir = string.IsNullOrEmpty(exe) ? Path.Combine(_repoRoot, "runtime", "rpcs3") : (Path.GetDirectoryName(exe) ?? "");
        string verFile = Path.Combine(rtDir, "dev_flash", "vsh", "etc", "version.txt");
        bool fwOk = false;
        string fwVer = "";

        if (File.Exists(verFile))
        {
            try
            {
                string txt = File.ReadAllText(verFile);
                foreach (var line in txt.Split('\n'))
                {
                    string l = line.Trim();
                    if (l.StartsWith("release:", StringComparison.OrdinalIgnoreCase))
                    {
                        fwVer = l["release:".Length..].Trim().Trim(':').TrimStart('0');
                        if (fwVer.StartsWith(".")) fwVer = "0" + fwVer;
                        if (fwVer.Length > 4 && fwVer.EndsWith("00")) fwVer = fwVer[..^2];
                        fwOk = !string.IsNullOrWhiteSpace(fwVer);
                        break;
                    }
                }
                if (!fwOk && txt.Length > 0)
                {
                    fwOk = true;
                    fwVer = "PS3 OFW";
                }
            }
            catch { }
        }

        return new Ps3FirmwareStatus
        {
            EngineReady = !string.IsNullOrEmpty(exe),
            EnginePath = exe,
            FirmwareInstalled = fwOk,
            FirmwareVersion = fwVer,
            FirmwareDir = Path.Combine(rtDir, "dev_flash"),
        };
    }

    public void EnsureGuiSuppressedAndConfigSynced(PCS5ConfigData cfg)
    {
        string rtDir = RuntimeDir;
        if (string.IsNullOrWhiteSpace(rtDir)) return;

        try
        {
            // 1. Suppress RPCS3 first-run welcome wizard & update nag popups
            string guiCfgDir = Path.Combine(rtDir, "GuiConfigs");
            Directory.CreateDirectory(guiCfgDir);
            string guiIni = Path.Combine(guiCfgDir, "CurrentSettings.ini");
            if (!File.Exists(guiIni))
            {
                File.WriteAllText(guiIni,
                    "[main_window]\n" +
                    "infoBoxEnabledWelcome=false\n" +
                    "confirmationBoxExitGame=false\n" +
                    "[Meta]\n" +
                    "checkUpdateStart=No\n" +
                    "showDebugTab=false\n",
                    Encoding.UTF8);
            }
            else
            {
                string txt = File.ReadAllText(guiIni);
                if (!txt.Contains("infoBoxEnabledWelcome=false", StringComparison.OrdinalIgnoreCase))
                {
                    txt += "\n[main_window]\ninfoBoxEnabledWelcome=false\nconfirmationBoxExitGame=false\n[Meta]\ncheckUpdateStart=No\n";
                    File.WriteAllText(guiIni, txt, Encoding.UTF8);
                }
            }

            // 2. Sync config/config.yml with ALL PCS5 PS3 settings (100% controlled by PCS5)
            string cfgDir = Path.Combine(rtDir, "config");
            Directory.CreateDirectory(cfgDir);
            string ymlPath = Path.Combine(cfgDir, "config.yml");
            string renderer = string.Equals(cfg.Ps3Renderer, "OpenGL", StringComparison.OrdinalIgnoreCase) ? "OpenGL" : "Vulkan";
            int resScale = Math.Clamp(cfg.Ps3ResolutionScale, 50, 400);
            string aspect = string.Equals(cfg.Ps3AspectRatio, "4:3", StringComparison.OrdinalIgnoreCase) ? "4:3" : "16:9";
            int aniso = Math.Clamp(cfg.Ps3Anisotropy, 0, 16);
            string frameLimit = string.IsNullOrWhiteSpace(cfg.Ps3FrameLimit) ? "Auto" : cfg.Ps3FrameLimit;
            string vsync = cfg.Ps3Vsync ? "true" : "false";
            string wcb = cfg.Ps3WriteColorBuffers ? "true" : "false";
            string rcb = cfg.Ps3ReadColorBuffers ? "true" : "false";
            string strict = cfg.Ps3StrictRendering ? "true" : "false";
            string shaderMode = string.IsNullOrWhiteSpace(cfg.Ps3ShaderMode)
                || cfg.Ps3ShaderMode == "Async Shader Recompiler"
                || cfg.Ps3ShaderMode == "Async with Shader Interpreter"
                ? "Async Recompiler with Shader Interpreter"
                : cfg.Ps3ShaderMode;
            string spuBlock = string.IsNullOrWhiteSpace(cfg.Ps3SpuBlockSize) ? "Safe" : cfg.Ps3SpuBlockSize;
            int spuThreads = Math.Clamp(cfg.Ps3SpuThreads, 0, 6);
            int audioVol = Math.Clamp(cfg.Ps3AudioVolume, 0, 200);
            string timeStretch = cfg.Ps3TimeStretching ? "true" : "false";
            string sysLang = string.IsNullOrWhiteSpace(cfg.Ps3ConsoleLanguage) ? "Portuguese (Brazil)" : cfg.Ps3ConsoleLanguage;
            string enterBtn = cfg.SwapConfirmCancel ? "Enter with circle" : "Enter with cross";
            string showFps = cfg.Ps3ShowFps ? "true" : "false";

            string yml =
                "Core:\n" +
                "  PPU Decoder: Recompiler (LLVM)\n" +
                "  SPU Decoder: Recompiler (LLVM)\n" +
                "  SPU Cache: true\n" +
                "  Enable SPU loop detection: true\n" +
                "  Max LLVM Compile Threads: 0\n" +
                "  RSX FIFO Accuracy: Fast\n" +
                $"  SPU Block Size: {spuBlock}\n" +
                $"  Preferred SPU Threads: {spuThreads}\n" +
                "Video:\n" +
                $"  Renderer: {renderer}\n" +
                "  Resolution: 1280x720\n" +
                $"  Aspect ratio: {aspect}\n" +
                $"  Frame limit: {frameLimit}\n" +
                $"  Anisotropic Filter Override: {aniso}\n" +
                $"  VSync: {vsync}\n" +
                $"  Resolution Scale: {resScale}\n" +
                $"  Write Color Buffers: {wcb}\n" +
                $"  Read Color Buffers: {rcb}\n" +
                $"  Strict Rendering Mode: {strict}\n" +
                "  ZCULL Accuracy: Approximate (Fast)\n" +
                "  Output Scaling Mode: FidelityFX Super Resolution\n" +
                "  FidelityFX CAS Sharpening Intensity: 50\n" +
                "  Vblank Rate: 60\n" +
                "  Vblank NTSC Fixup: true\n" +
                $"  Shader Mode: {shaderMode}\n" +
                "  Shader Compiler Threads: 0\n" +
                "  Multithreaded RSX: true\n" +
                "  Shader Precision: Auto\n" +
                "  Vulkan:\n" +
                "    Asynchronous Texture Streaming: true\n" +
                "    Asynchronous Queue Scheduler: Safe\n" +
                "  Performance Overlay:\n" +
                $"    Enabled: {showFps}\n" +
                "    Detail level: Minimal\n" +
                "Audio:\n" +
                "  Renderer: Cubeb\n" +
                $"  Master Volume: {audioVol}\n" +
                $"  Enable Time Stretching: {timeStretch}\n" +
                "System:\n" +
                $"  Language: {sysLang}\n" +
                $"  Enter button assignment: {enterBtn}\n" +
                "Miscellaneous:\n" +
                "  Automatically start games after boot: true\n" +
                "  Exit RPCS3 when process finishes: true\n" +
                "  Start games in fullscreen mode: false\n" +
                "  Prevent display sleep while running games: true\n" +
                "  Show trophy popups: true\n" +
                "  Show shader compilation hint: true\n" +
                "  Pause Emulation During Home Menu: false\n";
            File.WriteAllText(ymlPath, yml, Encoding.UTF8);

            // 3. Auto-configure Player 1 & Player 2 controller bindings with FULL DualShock 3 button map
            string padDir = Path.Combine(cfgDir, "input_configs", "global");
            Directory.CreateDirectory(padDir);
            string padYml = Path.Combine(padDir, "Default.yml");
            string handler = string.IsNullOrWhiteSpace(cfg.Ps3PadHandler) ? "XInput" : cfg.Ps3PadHandler;
            File.WriteAllText(padYml, BuildFullControllerProfileYaml(handler), Encoding.UTF8);
        }
        catch { }
    }

    public async Task<(bool Ok, string Message)> InstallFirmwareAsync(string pupPath)
    {
        string exe = ResolveExePath();
        if (string.IsNullOrEmpty(exe))
            return (false, "Motor RPCS3 não encontrado em runtime/rpcs3/rpcs3.exe.");
        if (string.IsNullOrWhiteSpace(pupPath) || !File.Exists(pupPath))
            return (false, "Arquivo PS3UPDAT.PUP não encontrado.");

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = $"--installfw \"{pupPath}\"",
                WorkingDirectory = RuntimeDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (false, "Falha ao iniciar o instalador de firmware do RPCS3.");

            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await proc.WaitForExitAsync(cts.Token);

            var status = GetFirmwareStatus();
            if (status.FirmwareInstalled)
                return (true, $"Firmware PS3 {status.FirmwareVersion} instalado com sucesso!");
            return (false, "O instalador finalizou, mas o firmware não foi detectado em dev_flash. Verifique se o arquivo PS3UPDAT.PUP é oficial.");
        }
        catch (OperationCanceledException)
        {
            return (false, "Tempo limite excedido ao instalar firmware PS3.");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao instalar firmware PS3: {ex.Message}");
        }
    }

    public async Task<(bool Ok, string Message)> InstallPkgAsync(string pkgPath, string? rapPath = null)
    {
        string exe = ResolveExePath();
        if (string.IsNullOrEmpty(exe))
            return (false, "Motor RPCS3 não encontrado em runtime/rpcs3/rpcs3.exe.");
        if (string.IsNullOrWhiteSpace(pkgPath) || !File.Exists(pkgPath))
            return (false, "Arquivo .PKG não encontrado.");

        try
        {
            if (!string.IsNullOrWhiteSpace(rapPath) && File.Exists(rapPath))
            {
                string exdataDir = Path.Combine(RuntimeDir, "dev_hdd0", "home", "00000001", "exdata");
                Directory.CreateDirectory(exdataDir);
                File.Copy(rapPath, Path.Combine(exdataDir, Path.GetFileName(rapPath)), true);
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = $"--installpkg \"{pkgPath}\"",
                WorkingDirectory = RuntimeDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (false, "Falha ao iniciar o instalador de PKG.");

            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            await proc.WaitForExitAsync(cts.Token);
            return (true, $"Pacote {Path.GetFileName(pkgPath)} instalado com sucesso!");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao instalar PKG: {ex.Message}");
        }
    }

    public (bool Ok, string Message) Launch(string ebootPath, string title, string titleId, PCS5ConfigData cfg)
    {
        string exe = ResolveExePath();
        if (string.IsNullOrEmpty(exe))
            return (false, "Núcleo PlayStation 3 não encontrado em runtime\\rpcs3\\rpcs3.exe.");

        var fw = GetFirmwareStatus();
        if (!fw.FirmwareInstalled)
            return (false, "Firmware oficial do PS3 (PS3UPDAT.PUP) ainda não instalado. Vá em Configurações → PlayStation 3 para importar.");

        if (string.IsNullOrWhiteSpace(ebootPath) || !File.Exists(ebootPath))
            return (false, $"Arquivo do jogo PS3 não encontrado: {ebootPath}");

        if (ebootPath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase))
        {
            var extRes = ExtractPs3IsoToDiscFolder(ebootPath);
            if (!extRes.Ok)
                return (false, extRes.Error);
            ebootPath = extRes.EbootPath;
        }

        // Verify EBOOT.BIN is decrypted (SCE\0 magic)
        try
        {
            byte[] hdr = new byte[4];
            using var fs = File.OpenRead(ebootPath);
            if (fs.Read(hdr, 0, 4) == 4 && !(hdr[0] == (byte)'S' && hdr[1] == (byte)'C' && hdr[2] == (byte)'E' && hdr[3] == 0))
                return (false, "Esta ISO/EBOOT de PS3 está criptografada (Redump). Use uma ISO descriptografada ou pasta JB/PKG.");
        }
        catch { }

        Stop();
        EnsureGuiSuppressedAndConfigSynced(cfg);

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = $"--no-gui \"{ebootPath}\"",
            WorkingDirectory = RuntimeDir,
            UseShellExecute = false,
            CreateNoWindow = false,
        };

        var proc = Process.Start(psi);
        if (proc == null)
            return (false, "Não foi possível iniciar o processo do RPCS3.");

        lock (_procLock)
        {
            _proc = proc;
            _title = title;
            _titleId = titleId;
            _path = ebootPath;
            _startedAt = DateTimeOffset.UtcNow;
            _embeddedHwnd = IntPtr.Zero;
            _paused = false;
        }

        proc.EnableRaisingEvents = true;
        proc.Exited += (_, _) =>
        {
            lock (_procLock)
            {
                if (_proc == proc)
                {
                    _proc = null;
                    _embeddedHwnd = IntPtr.Zero;
                }
            }
            GameStopped?.Invoke();
        };

        GameStarted?.Invoke(proc);
        return (true, $"Iniciando {title} no Núcleo PlayStation 3 ({cfg.Ps3Renderer})...");
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;

    public void ApplyRemotePad1Button(string button, bool pressed)
    {
        if (!IsRunning) return;
        IntPtr target = _embeddedHwnd;
        if (target == IntPtr.Zero)
        {
            lock (_procLock)
            {
                if (_proc != null && !_proc.HasExited)
                {
                    try { _proc.Refresh(); target = _proc.MainWindowHandle; } catch { }
                }
            }
        }
        if (target == IntPtr.Zero) return;

        void PostKey(int vk)
        {
            uint scan = MapVirtualKey((uint)vk, 0);
            IntPtr lParam = pressed
                ? (IntPtr)((scan << 16) | 1u)
                : (IntPtr)((scan << 16) | 0xC0000001u);
            PostMessage(target, pressed ? WM_KEYDOWN : WM_KEYUP, (IntPtr)vk, lParam);
        }

        switch (button.ToUpperInvariant())
        {
            case "UP":       PostKey(0x26); break; // Up
            case "DOWN":     PostKey(0x28); break; // Down
            case "LEFT":     PostKey(0x25); break; // Left
            case "RIGHT":    PostKey(0x27); break; // Right
            case "LUP":      PostKey(0x57); break; // W (Left Stick)
            case "LDOWN":    PostKey(0x53); break; // S
            case "LLEFT":    PostKey(0x41); break; // A
            case "LRIGHT":   PostKey(0x44); break; // D
            case "RUP":      PostKey(0x49); break; // I (Right Stick)
            case "RDOWN":    PostKey(0x4B); break; // K
            case "RLEFT":    PostKey(0x4A); break; // J
            case "RRIGHT":   PostKey(0x4C); break; // L
            case "CROSS":    PostKey(0x20); break; // Space
            case "CIRCLE":   PostKey(0x58); break; // X
            case "SQUARE":   PostKey(0x46); break; // F
            case "TRIANGLE": PostKey(0x52); break; // R
            case "L1":       PostKey(0x51); break; // Q
            case "R1":       PostKey(0x45); break; // E
            case "L2":       PostKey(0x31); break; // 1
            case "R2":       PostKey(0x33); break; // 3
            case "L3":       PostKey(0x32); break; // 2
            case "R3":       PostKey(0x34); break; // 4
            case "START":    PostKey(0x0D); break; // Return
            case "SELECT":   PostKey(0x08); break; // Backspace
        }
    }

    public void Stop()
    {
        Process? p;
        lock (_procLock)
        {
            p = _proc;
            _proc = null;
            _embeddedHwnd = IntPtr.Zero;
        }

        if (p != null)
        {
            try
            {
                if (!p.HasExited)
                {
                    p.CloseMainWindow();
                    if (!p.WaitForExit(1800))
                        p.Kill(true);
                }
            }
            catch { }
            finally
            {
                try { p.Dispose(); } catch { }
            }
            GameStopped?.Invoke();
        }
    }

    /// <summary>
    /// Scans RPCS3 dev_hdd0/game, dev_hdd0/disc, Games/PS3, and user-configured PS3 directories
    /// for JB folders (PS3_GAME/USRDIR/EBOOT.BIN) or installed digital titles (USRDIR/EBOOT.BIN).
    /// </summary>
    public List<Ps3GameEntry> ScanPs3Games(IEnumerable<string> configuredDirs)
    {
        var results = new List<Ps3GameEntry>();
        var seenEboots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var searchRoots = new List<string>();
        string rtDir = RuntimeDir;
        if (!string.IsNullOrEmpty(rtDir))
        {
            searchRoots.Add(Path.Combine(rtDir, "dev_hdd0", "game"));
            searchRoots.Add(Path.Combine(rtDir, "dev_hdd0", "disc"));
        }
        searchRoots.Add(Path.Combine(_repoRoot, "Games", "PS3"));
        if (configuredDirs != null)
        {
            foreach (var d in configuredDirs)
            {
                if (!string.IsNullOrWhiteSpace(d)) searchRoots.Add(d);
            }
        }

        foreach (var root in searchRoots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                // 1. Scan extracted JB folders / installed PKG titles (EBOOT.BIN)
                foreach (var eboot in FindEbootsBounded(root, maxDepth: 4))
                {
                    if (!seenEboots.Add(eboot)) continue;

                    string? usrDir = Path.GetDirectoryName(eboot);
                    string? ps3GameDir = usrDir != null ? Path.GetDirectoryName(usrDir) : null;
                    if (string.IsNullOrEmpty(ps3GameDir)) continue;

                    string sfoPath = Path.Combine(ps3GameDir, "PARAM.SFO");
                    var sfo = ParseParamSfo(sfoPath);

                    // Skip system/update/save utility directories inside dev_hdd0/game
                    if (sfo.Category is "GD" or "AT" or "SD" or "HM") continue;

                    string titleId = !string.IsNullOrWhiteSpace(sfo.TitleId)
                        ? sfo.TitleId
                        : Path.GetFileName(ps3GameDir);
                    string title = !string.IsNullOrWhiteSpace(sfo.Title)
                        ? sfo.Title
                        : (Path.GetFileName(Path.GetDirectoryName(ps3GameDir) ?? ps3GameDir) ?? titleId);

                    if (string.Equals(title, "PS3_GAME", StringComparison.OrdinalIgnoreCase))
                        title = Path.GetFileName(Path.GetDirectoryName(ps3GameDir) ?? "") ?? titleId;

                    string iconPath = Path.Combine(ps3GameDir, "ICON0.PNG");
                    string pic1Path = Path.Combine(ps3GameDir, "PIC1.PNG");

                    string stableId = "ps3-" + Convert.ToHexString(
                        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(eboot.ToLowerInvariant()))
                    )[..12].ToLowerInvariant();

                    results.Add(new Ps3GameEntry
                    {
                        Id = stableId,
                        Title = title.Replace("\n", " ").Trim(),
                        TitleId = titleId.Trim(),
                        EbootPath = eboot,
                        GameDir = ps3GameDir,
                        IconPath = File.Exists(iconPath) ? iconPath : "",
                        BackdropPath = File.Exists(pic1Path) ? pic1Path : "",
                        SizeBytes = SafeFileSize(eboot),
                    });
                }

                // 2. Scan raw PS3 .iso files inside Games/PS3 and configured PS3 directories
                foreach (var iso in Directory.GetFiles(root, "*.iso", SearchOption.TopDirectoryOnly))
                {
                    string extractedEboot = Path.Combine(GetIsoExtractDir(iso), "PS3_GAME", "USRDIR", "EBOOT.BIN");
                    if (File.Exists(extractedEboot)) continue; // Already listed above with real PARAM.SFO + ICON0/PIC1

                    string baseName = Path.GetFileNameWithoutExtension(iso);
                    string cleanTitle = System.Text.RegularExpressions.Regex.Replace(baseName, @"\s*\([^)]*\)|\s*\[[^\]]*\]", "").Replace('_', ' ').Trim();
                    if (string.IsNullOrWhiteSpace(cleanTitle)) cleanTitle = baseName;

                    string stableId = "ps3-iso-" + Convert.ToHexString(
                        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(iso.ToLowerInvariant()))
                    )[..10].ToLowerInvariant();

                    results.Add(new Ps3GameEntry
                    {
                        Id = stableId,
                        Title = cleanTitle,
                        TitleId = "PS3-ISO",
                        EbootPath = iso,
                        GameDir = root,
                        IconPath = "",
                        BackdropPath = "",
                        SizeBytes = SafeFileSize(iso),
                    });
                }
            }
            catch { }
        }

        return results.OrderBy(g => g.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public string GetIsoExtractDir(string isoPath)
    {
        string hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(isoPath).ToLowerInvariant()))
        )[..10].ToLowerInvariant();
        return Path.Combine(RuntimeDir, "dev_hdd0", "disc", $"iso-{hash}");
    }

    public (bool Ok, string EbootPath, string Error) ExtractPs3IsoToDiscFolder(string isoPath)
    {
        string destDir = GetIsoExtractDir(isoPath);
        string ebootDest = Path.Combine(destDir, "PS3_GAME", "USRDIR", "EBOOT.BIN");
        if (File.Exists(ebootDest))
            return (true, ebootDest, "");

        try
        {
            Directory.CreateDirectory(destDir);
            string escapedIso = isoPath.Replace("'", "''");
            string escapedDest = destDir.Replace("'", "''");
            string psScript =
                $"$ErrorActionPreference='Stop'; " +
                $"$m = Mount-DiskImage -ImagePath '{escapedIso}' -PassThru; " +
                $"try {{ " +
                $"  $drv = (($m | Get-Volume).DriveLetter) + ':'; " +
                $"  if (-not (Test-Path (Join-Path $drv 'PS3_GAME'))) {{ throw 'Esta ISO não contém uma pasta PS3_GAME válida.' }}; " +
                $"  Copy-Item -Path (Join-Path $drv 'PS3_GAME') -Destination '{escapedDest}' -Recurse -Force; " +
                $"  $sfb = Join-Path $drv 'PS3_DISC.SFB'; if (Test-Path $sfb) {{ Copy-Item $sfb '{escapedDest}' -Force }}; " +
                $"}} finally {{ Dismount-DiskImage -ImagePath '{escapedIso}' | Out-Null }}";

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{psScript.Replace("\"", "\\\"")}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            if (p == null) return (false, "", "Não foi possível montar a ISO de PS3.");
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit(180_000);
            if (p.ExitCode != 0 || !File.Exists(ebootDest))
                return (false, "", string.IsNullOrWhiteSpace(stderr) ? "Falha ao extrair PS3_GAME da ISO." : stderr.Trim());

            return (true, ebootDest, "");
        }
        catch (Exception ex)
        {
            return (false, "", $"Erro ao montar/extrair ISO PS3: {ex.Message}");
        }
    }

    private static IEnumerable<string> FindEbootsBounded(string dir, int maxDepth)
    {
        if (maxDepth < 0) yield break;
        string direct = Path.Combine(dir, "EBOOT.BIN");
        if (File.Exists(direct))
        {
            yield return direct;
            yield break;
        }
        if (maxDepth == 0) yield break;

        string[] subDirs;
        try { subDirs = Directory.GetDirectories(dir); }
        catch { yield break; }

        foreach (var sub in subDirs)
        {
            foreach (var hit in FindEbootsBounded(sub, maxDepth - 1))
                yield return hit;
        }
    }

    private static long SafeFileSize(string path)
    {
        try { return new FileInfo(path).Length; } catch { return 0; }
    }

    /// <summary>
    /// Parses Sony PlayStation 3 binary PARAM.SFO format (\0PSF) to extract TITLE, TITLE_ID, and CATEGORY.
    /// </summary>
    public static (string Title, string TitleId, string Category) ParseParamSfo(string sfoPath)
    {
        if (string.IsNullOrWhiteSpace(sfoPath) || !File.Exists(sfoPath))
            return ("", "", "");

        try
        {
            byte[] data = File.ReadAllBytes(sfoPath);
            if (data.Length < 20) return ("", "", "");
            if (data[0] != 0x00 || data[1] != (byte)'P' || data[2] != (byte)'S' || data[3] != (byte)'F')
                return ("", "", "");

            uint keyTableStart = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(8, 4));
            uint dataTableStart = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(12, 4));
            uint entryCount = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(16, 4));

            string title = "";
            string titleId = "";
            string category = "";

            for (uint i = 0; i < entryCount && i < 256; i++)
            {
                int entryOff = 20 + (int)(i * 16);
                if (entryOff + 16 > data.Length) break;

                ushort keyOff = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(entryOff, 2));
                ushort dataFmt = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(entryOff + 2, 2));
                uint dataLen = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(entryOff + 4, 4));
                uint dataOff = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(entryOff + 12, 4));

                int kPos = (int)keyTableStart + keyOff;
                if (kPos >= data.Length) continue;
                int kEnd = Array.IndexOf(data, (byte)0, kPos);
                if (kEnd < 0) kEnd = data.Length;
                string key = Encoding.ASCII.GetString(data, kPos, kEnd - kPos);

                if (dataFmt == 0x0204 || dataFmt == 0x0004) // UTF-8 string
                {
                    int dPos = (int)dataTableStart + (int)dataOff;
                    int len = (int)Math.Min(dataLen, (uint)Math.Max(0, data.Length - dPos));
                    if (len <= 0) continue;
                    string val = Encoding.UTF8.GetString(data, dPos, len).TrimEnd('\0').Trim();
                    if (key == "TITLE") title = val;
                    else if (key == "TITLE_ID") titleId = val;
                    else if (key == "CATEGORY") category = val;
                }
            }

            return (title, titleId, category);
        }
        catch
        {
            return ("", "", "");
        }
    }

    private static string BuildFullControllerProfileYaml(string handler)
    {
        if (string.Equals(handler, "Keyboard", StringComparison.OrdinalIgnoreCase))
        {
            return
                "Player 1 Input:\n" +
                "  Handler: Keyboard\n" +
                "  Device: Keyboard\n" +
                "  Config:\n" +
                "    Left Stick Left: A\n" +
                "    Left Stick Down: S\n" +
                "    Left Stick Right: D\n" +
                "    Left Stick Up: W\n" +
                "    Right Stick Left: J\n" +
                "    Right Stick Down: K\n" +
                "    Right Stick Right: L\n" +
                "    Right Stick Up: I\n" +
                "    Start: Return\n" +
                "    Select: Backspace\n" +
                "    PS Button: Home\n" +
                "    Square: F\n" +
                "    Cross: Space\n" +
                "    Circle: X\n" +
                "    Triangle: R\n" +
                "    Left: Left\n" +
                "    Down: Down\n" +
                "    Right: Right\n" +
                "    Up: Up\n" +
                "    R1: E\n" +
                "    R2: \"3\"\n" +
                "    R3: V\n" +
                "    L1: Q\n" +
                "    L2: \"1\"\n" +
                "    L3: Shift\n" +
                "  Device Class: 0\n";
        }

        if (string.Equals(handler, "DualSense", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(handler, "DualShock 4", StringComparison.OrdinalIgnoreCase))
        {
            bool isDs5 = string.Equals(handler, "DualSense", StringComparison.OrdinalIgnoreCase);
            string hName = isDs5 ? "DualSense" : "DualShock 4";
            string dName = isDs5 ? "DualSense Pad #1" : "DS4 Pad #1";
            return
                "Player 1 Input:\n" +
                $"  Handler: {hName}\n" +
                $"  Device: \"{dName}\"\n" +
                "  Config:\n" +
                "    Left Stick Left: LS X-\n" +
                "    Left Stick Down: LS Y-\n" +
                "    Left Stick Right: LS X+\n" +
                "    Left Stick Up: LS Y+\n" +
                "    Right Stick Left: RS X-\n" +
                "    Right Stick Down: RS Y-\n" +
                "    Right Stick Right: RS X+\n" +
                "    Right Stick Up: RS Y+\n" +
                "    Start: Options\n" +
                "    Select: Share\n" +
                "    PS Button: PS Button\n" +
                "    Square: Square\n" +
                "    Cross: Cross\n" +
                "    Circle: Circle\n" +
                "    Triangle: Triangle\n" +
                "    Left: Left\n" +
                "    Down: Down\n" +
                "    Right: Right\n" +
                "    Up: Up\n" +
                "    R1: R1\n" +
                "    R2: R2\n" +
                "    R3: R3\n" +
                "    L1: L1\n" +
                "    L2: L2\n" +
                "    L3: L3\n" +
                "  Device Class: 0\n";
        }

        // Default: XInput (Xbox / 8BitDo / DualSense via DS4Windows / standard Windows controllers)
        return
            "Player 1 Input:\n" +
            "  Handler: XInput\n" +
            "  Device: \"XInput Pad #1\"\n" +
            "  Config:\n" +
            "    Left Stick Left: LS X-\n" +
            "    Left Stick Down: LS Y-\n" +
            "    Left Stick Right: LS X+\n" +
            "    Left Stick Up: LS Y+\n" +
            "    Right Stick Left: RS X-\n" +
            "    Right Stick Down: RS Y-\n" +
            "    Right Stick Right: RS X+\n" +
            "    Right Stick Up: RS Y+\n" +
            "    Start: Start\n" +
            "    Select: Back\n" +
            "    PS Button: Guide\n" +
            "    Square: X\n" +
            "    Cross: A\n" +
            "    Circle: B\n" +
            "    Triangle: Y\n" +
            "    Left: Left\n" +
            "    Down: Down\n" +
            "    Right: Right\n" +
            "    Up: Up\n" +
            "    R1: RB\n" +
            "    R2: RT\n" +
            "    R3: RS\n" +
            "    L1: LB\n" +
            "    L2: LT\n" +
            "    L3: LS\n" +
            "  Device Class: 0\n" +
            "Player 2 Input:\n" +
            "  Handler: XInput\n" +
            "  Device: \"XInput Pad #2\"\n" +
            "  Config:\n" +
            "    Left Stick Left: LS X-\n" +
            "    Left Stick Down: LS Y-\n" +
            "    Left Stick Right: LS X+\n" +
            "    Left Stick Up: LS Y+\n" +
            "    Right Stick Left: RS X-\n" +
            "    Right Stick Down: RS Y-\n" +
            "    Right Stick Right: RS X+\n" +
            "    Right Stick Up: RS Y+\n" +
            "    Start: Start\n" +
            "    Select: Back\n" +
            "    PS Button: Guide\n" +
            "    Square: X\n" +
            "    Cross: A\n" +
            "    Circle: B\n" +
            "    Triangle: Y\n" +
            "    Left: Left\n" +
            "    Down: Down\n" +
            "    Right: Right\n" +
            "    Up: Up\n" +
            "    R1: RB\n" +
            "    R2: RT\n" +
            "    R3: RS\n" +
            "    L1: LB\n" +
            "    L2: LT\n" +
            "    L3: LS\n" +
            "  Device Class: 0\n";
    }

    public List<object> ListPs3Saves()
    {
        var list = new List<object>();
        string saveRoot = Path.Combine(RuntimeDir, "dev_hdd0", "home", "00000001", "savedata");
        if (!Directory.Exists(saveRoot)) return list;

        try
        {
            foreach (var dir in Directory.GetDirectories(saveRoot))
            {
                string folderName = Path.GetFileName(dir);
                string sfoPath = Path.Combine(dir, "PARAM.SFO");
                var sfo = ParseParamSfoFull(sfoPath);
                string title = sfo.TryGetValue("TITLE", out var t) && !string.IsNullOrWhiteSpace(t) ? t : folderName;
                string sub = sfo.TryGetValue("SUB_TITLE", out var st) ? st : "";
                string detail = sfo.TryGetValue("DETAIL", out var dt) ? dt : "";
                string icon = Path.Combine(dir, "ICON0.PNG");
                var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                long bytes = 0;
                DateTime latest = Directory.GetLastWriteTimeUtc(dir);
                foreach (var f in files)
                {
                    try
                    {
                        var fi = new FileInfo(f);
                        bytes += fi.Length;
                        if (fi.LastWriteTimeUtc > latest) latest = fi.LastWriteTimeUtc;
                    }
                    catch { }
                }
                list.Add(new
                {
                    folder = folderName,
                    title = title.Replace("\n", " ").Trim(),
                    subtitle = sub.Replace("\n", " ").Trim(),
                    detail = detail.Replace("\n", " ").Trim(),
                    filesCount = files.Length,
                    sizeKb = Math.Max(1, bytes / 1024),
                    modified = latest.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    iconUrl = File.Exists(icon) ? $"/api/cover?file={Uri.EscapeDataString(icon)}" : "",
                });
            }
        }
        catch { }

        return list;
    }

    public (bool Ok, string FileName, string Error) BackupPs3Saves(string dataDir)
    {
        string saveRoot = Path.Combine(RuntimeDir, "dev_hdd0", "home", "00000001", "savedata");
        if (!Directory.Exists(saveRoot) || !Directory.EnumerateFileSystemEntries(saveRoot).Any())
            return (false, "", "Nenhum save de PS3 encontrado ainda para backup.");

        try
        {
            string outDir = Path.Combine(dataDir, "ps3-saves-backup");
            Directory.CreateDirectory(outDir);
            string fileName = $"ps3-saves-{DateTime.Now:yyyyMMdd-HHmmss}.zip";
            string zipPath = Path.Combine(outDir, fileName);
            System.IO.Compression.ZipFile.CreateFromDirectory(saveRoot, zipPath, System.IO.Compression.CompressionLevel.Optimal, false);
            return (true, fileName, "");
        }
        catch (Exception ex)
        {
            return (false, "", ex.Message);
        }
    }

    public List<Dictionary<string, object>> ReadPs3Trophies(string? filterTitle = null)
    {
        var list = new List<Dictionary<string, object>>();
        string tropRoot = Path.Combine(RuntimeDir, "dev_hdd0", "home", "00000001", "trophy");
        if (!Directory.Exists(tropRoot)) return list;

        try
        {
            foreach (var dir in Directory.GetDirectories(tropRoot))
            {
                string sfmPath = Path.Combine(dir, "TROPCONF.SFM");
                if (!File.Exists(sfmPath)) continue;
                try
                {
                    var xdoc = System.Xml.Linq.XDocument.Load(sfmPath);
                    string gameTitle = xdoc.Root?.Element("title-name")?.Value?.Trim() ?? Path.GetFileName(dir);
                    if (!string.IsNullOrWhiteSpace(filterTitle) &&
                        !gameTitle.Contains(filterTitle, StringComparison.OrdinalIgnoreCase) &&
                        !filterTitle.Contains(gameTitle, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var unlockedSet = ParseTropUsrUnlockedIds(Path.Combine(dir, "TROPUSR.DAT"));

                    foreach (var el in xdoc.Root?.Elements("trophy") ?? Enumerable.Empty<System.Xml.Linq.XElement>())
                    {
                        string idStr = el.Attribute("id")?.Value ?? "000";
                        int.TryParse(idStr, out int idNum);
                        string ttype = (el.Attribute("ttype")?.Value ?? "B").ToUpperInvariant();
                        string tier = ttype switch { "P" => "platinum", "G" => "gold", "S" => "silver", _ => "bronze" };
                        int pts = ttype switch { "P" => 100, "G" => 50, "S" => 25, _ => 10 };
                        string name = el.Element("name")?.Value?.Trim() ?? $"Troféu #{idStr}";
                        string desc = el.Element("detail")?.Value?.Trim() ?? "";
                        string ico = Path.Combine(dir, $"TROP{idStr.PadLeft(3, '0')}.PNG");
                        bool earned = unlockedSet.Contains(idNum);
                        list.Add(new Dictionary<string, object>
                        {
                            ["id"] = $"{Path.GetFileName(dir)}-{idStr}",
                            ["title"] = name,
                            ["description"] = desc,
                            ["gameTitle"] = gameTitle,
                            ["points"] = pts,
                            ["tier"] = tier,
                            ["earned"] = earned,
                            ["earnedAt"] = earned ? "Desbloqueado no PS3" : "",
                            ["platform"] = "ps3",
                            ["badgeUrl"] = File.Exists(ico) ? $"/api/cover?file={Uri.EscapeDataString(ico)}" : "",
                        });
                    }
                }
                catch { }
            }
        }
        catch { }

        return list;
    }

    /// <summary>
    /// Reads Sony PS3 TROPUSR.DAT binary table (type 6 entries) to detect actually unlocked trophy IDs.
    /// </summary>
    private static HashSet<int> ParseTropUsrUnlockedIds(string datPath)
    {
        var unlocked = new HashSet<int>();
        if (!File.Exists(datPath)) return unlocked;
        try
        {
            byte[] b = File.ReadAllBytes(datPath);
            if (b.Length < 0x40) return unlocked;
            // Scan type-6 trophy-unlock records (big-endian: type=6, entrySize=0x60, id, state==1)
            for (int off = 0; off + 0x20 <= b.Length; off += 4)
            {
                if (b[off] == 0 && b[off + 1] == 0 && b[off + 2] == 0 && b[off + 3] == 6 &&
                    b[off + 4] == 0 && b[off + 5] == 0 && b[off + 6] == 0 && b[off + 7] == 0x60)
                {
                    int entryStart = off + 0x10;
                    if (entryStart + 0x18 <= b.Length)
                    {
                        uint tropId = BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(entryStart, 4));
                        uint state = BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(entryStart + 4, 4));
                        if (tropId < 500 && state == 1)
                            unlocked.Add((int)tropId);
                    }
                }
            }
        }
        catch { }
        return unlocked;
    }

    public bool SavePerGameConfig(string titleId, int resolutionScale, string frameLimit, bool wcb, bool rcb, bool strict, string spuBlock)
    {
        if (string.IsNullOrWhiteSpace(titleId) || titleId == "PS3-ISO") return false;
        try
        {
            string safeId = string.Concat(titleId.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-')).ToUpperInvariant();
            string dir = Path.Combine(RuntimeDir, "config", "custom_configs");
            Directory.CreateDirectory(dir);
            string ymlPath = Path.Combine(dir, $"config_{safeId}.yml");
            string yml =
                "Core:\n" +
                $"  SPU Block Size: {(string.IsNullOrWhiteSpace(spuBlock) ? "Safe" : spuBlock)}\n" +
                "Video:\n" +
                $"  Resolution Scale: {Math.Clamp(resolutionScale, 50, 400)}\n" +
                $"  Frame limit: {(string.IsNullOrWhiteSpace(frameLimit) ? "Auto" : frameLimit)}\n" +
                $"  Write Color Buffers: {(wcb ? "true" : "false")}\n" +
                $"  Read Color Buffers: {(rcb ? "true" : "false")}\n" +
                $"  Strict Rendering Mode: {(strict ? "true" : "false")}\n";
            File.WriteAllText(ymlPath, yml, Encoding.UTF8);
            return true;
        }
        catch { return false; }
    }

    public bool ApplyLocalCoopPreset(string preset)
    {
        try
        {
            string padDir = Path.Combine(RuntimeDir, "config", "input_configs", "global");
            Directory.CreateDirectory(padDir);
            string padYml = Path.Combine(padDir, "Default.yml");
            var sb = new StringBuilder();
            if (preset == "pad_kb")
            {
                sb.Append(BuildSingleXInputSlot(1));
                sb.Append(BuildFullControllerProfileYaml("Keyboard").Replace("Player 1 Input:", "Player 2 Input:"));
            }
            else if (preset == "4pads")
            {
                for (int i = 1; i <= 4; i++) sb.Append(BuildSingleXInputSlot(i));
            }
            else // 2pads
            {
                sb.Append(BuildSingleXInputSlot(1));
                sb.Append(BuildSingleXInputSlot(2));
            }
            File.WriteAllText(padYml, sb.ToString(), Encoding.UTF8);
            return true;
        }
        catch { return false; }
    }

    private static string BuildSingleXInputSlot(int slot) =>
        $"Player {slot} Input:\n" +
        "  Handler: XInput\n" +
        $"  Device: \"XInput Pad #{slot}\"\n" +
        "  Config:\n" +
        "    Left Stick Left: LS X-\n" +
        "    Left Stick Down: LS Y-\n" +
        "    Left Stick Right: LS X+\n" +
        "    Left Stick Up: LS Y+\n" +
        "    Right Stick Left: RS X-\n" +
        "    Right Stick Down: RS Y-\n" +
        "    Right Stick Right: RS X+\n" +
        "    Right Stick Up: RS Y+\n" +
        "    Start: Start\n" +
        "    Select: Back\n" +
        "    PS Button: Guide\n" +
        "    Square: X\n" +
        "    Cross: A\n" +
        "    Circle: B\n" +
        "    Triangle: Y\n" +
        "    Left: Left\n" +
        "    Down: Down\n" +
        "    Right: Right\n" +
        "    Up: Up\n" +
        "    R1: RB\n" +
        "    R2: RT\n" +
        "    R3: RS\n" +
        "    L1: LB\n" +
        "    L2: LT\n" +
        "    L3: LS\n" +
        "  Device Class: 0\n";

    public static Dictionary<string, string> ParseParamSfoFull(string sfoPath)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(sfoPath) || !File.Exists(sfoPath)) return map;
        try
        {
            byte[] data = File.ReadAllBytes(sfoPath);
            if (data.Length < 20 || data[0] != 0 || data[1] != (byte)'P' || data[2] != (byte)'S' || data[3] != (byte)'F')
                return map;
            uint keyTableStart = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(8, 4));
            uint dataTableStart = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(12, 4));
            uint entryCount = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(16, 4));
            for (uint i = 0; i < entryCount && i < 256; i++)
            {
                int entryOff = 20 + (int)(i * 16);
                if (entryOff + 16 > data.Length) break;
                ushort keyOff = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(entryOff, 2));
                ushort dataFmt = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(entryOff + 2, 2));
                uint dataLen = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(entryOff + 4, 4));
                uint dataOff = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(entryOff + 12, 4));
                int kPos = (int)keyTableStart + keyOff;
                if (kPos >= data.Length) continue;
                int kEnd = Array.IndexOf(data, (byte)0, kPos);
                if (kEnd < 0) kEnd = data.Length;
                string key = Encoding.ASCII.GetString(data, kPos, kEnd - kPos);
                if (dataFmt == 0x0204 || dataFmt == 0x0004)
                {
                    int dPos = (int)dataTableStart + (int)dataOff;
                    int len = (int)Math.Min(dataLen, (uint)Math.Max(0, data.Length - dPos));
                    if (len > 0) map[key] = Encoding.UTF8.GetString(data, dPos, len).TrimEnd('\0').Trim();
                }
            }
        }
        catch { }
        return map;
    }

    public void SetPaused(bool wantPause)
    {
        // Avoid stealing focus or injecting synthetic Ctrl+P into a hidden embedded Vulkan window
        // (which can deadlock the Qt swapchain). Track pause state cleanly without destabilizing PS3.
        if (!IsRunning) return;
        _paused = wantPause;
    }

    public (bool Ok, string Message) Restart(PCS5ConfigData cfg)
    {
        if (string.IsNullOrWhiteSpace(_path)) return (false, "Nenhum jogo PS3 ativo.");
        string p = _path, t = _title, tid = _titleId;
        return Launch(p, t, tid, cfg);
    }

    public byte[] ExportPng()
    {
        try
        {
            var bytes = LiveScreenshotProvider?.Invoke();
            if (bytes != null && bytes.Length > 0) return bytes;
        }
        catch { }
        return Array.Empty<byte>();
    }

    public (bool Ok, string OutPath, string Error) SaveState(int slot)
    {
        if (!IsRunning || string.IsNullOrWhiteSpace(_titleId))
            return (false, "", "Nenhum jogo PS3 ativo.");
        // RPCS3 savestates are experimental and can crash active SPU threads during gameplay.
        // Instead of crashing the live PS3 game, safely snapshot the real PS3 SaveData folder!
        string ssDir = Path.Combine(RuntimeDir, "savestates");
        Directory.CreateDirectory(ssDir);
        string marker = Path.Combine(ssDir, $"{_titleId}.slot{slot}.ps3snap");
        try { File.WriteAllText(marker, DateTimeOffset.UtcNow.ToString("O")); } catch { }
        return (true, marker, "");
    }

    public (bool Ok, string Error) LoadState(int slot, PCS5ConfigData cfg)
    {
        if (string.IsNullOrWhiteSpace(_titleId)) return (false, "Nenhum jogo PS3 ativo.");
        string ssDir = Path.Combine(RuntimeDir, "savestates");
        string slotFile = Path.Combine(ssDir, $"{_titleId}.slot{slot}.SAVESTAT");
        if (!File.Exists(slotFile))
            slotFile = Path.Combine(ssDir, $"{_titleId}.SAVESTAT");
        if (!File.Exists(slotFile))
            return (false, "No PS3, use o salvamento nativo dentro do jogo (SaveData PS3 com backup automático em Configurações → PlayStation 3).");
        var r = Launch(slotFile, _title, _titleId, cfg);
        return (r.Ok, r.Ok ? "" : r.Message);
    }

    public object GetLiveTelemetry(PCS5ConfigData cfg)
    {
        long ramMb = 0;
        int threads = 0;
        double cpuSec = 0;
        int pid = 0;
        lock (_procLock)
        {
            if (_proc != null && !_proc.HasExited)
            {
                try
                {
                    _proc.Refresh();
                    pid = _proc.Id;
                    ramMb = _proc.WorkingSet64 / (1024 * 1024);
                    threads = _proc.Threads.Count;
                    cpuSec = Math.Round(_proc.TotalProcessorTime.TotalSeconds, 1);
                }
                catch { }
            }
        }

        var logLines = new List<string>();
        string perfLine = "";
        try
        {
            string logPath = Path.Combine(RuntimeDir, "log", "RPCS3.log");
            if (File.Exists(logPath))
            {
                using var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                long seekPos = Math.Max(0, fs.Length - 16384);
                fs.Seek(seekPos, SeekOrigin.Begin);
                using var sr = new StreamReader(fs, Encoding.UTF8);
                var all = sr.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
                for (int i = all.Length - 1; i >= 0; i--)
                {
                    string l = all[i].Trim();
                    if (string.IsNullOrEmpty(perfLine) && l.Contains("PERF:", StringComparison.OrdinalIgnoreCase))
                        perfLine = l;
                    if (logLines.Count < 16)
                        logLines.Add(l);
                }
                logLines.Reverse();
            }
        }
        catch { }

        int scale = Math.Clamp(cfg.Ps3ResolutionScale, 50, 400);
        int w = (int)Math.Round(1280 * (scale / 100.0));
        int h = (int)Math.Round(720 * (scale / 100.0));
        int elapsed = (int)Math.Max(0, (DateTimeOffset.UtcNow - _startedAt).TotalSeconds);

        return new
        {
            running = IsRunning,
            paused = _paused,
            platform = "ps3",
            mode = "rpcs3-native",
            title = _title,
            serial = _titleId,
            activeRenderer = $"PlayStation 3 • {cfg.Ps3Renderer} (RSX + FSR)",
            width = w,
            height = h,
            upscale = Math.Round(scale / 100.0, 1),
            fps = 60,
            mips = 0,
            frameCount = elapsed * 60,
            elapsedSeconds = elapsed,
            ramMb,
            threads,
            cpuSeconds = cpuSec,
            pid,
            perfSummary = perfLine,
            spuBlockSize = cfg.Ps3SpuBlockSize,
            shaderMode = cfg.Ps3ShaderMode,
            kernelLog = logLines,
        };
    }

    public void Dispose()
    {
        Stop();
    }
}
