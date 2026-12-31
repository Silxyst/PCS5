// language: C#, file: windows-app-shell/Pcsx2Engine.cs, target: PCS5 Official PCSX2 (Vulkan/DX12) Engine Host + PINE IPC
using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using PCS5.Core;

namespace PCS5;

/// <summary>
/// Drives the official PCSX2 v2.x (Vulkan / DirectX 12 / OpenGL) executable in
/// portable headless-UI mode (-nogui -batch) with automatic PCSX2.ini sync and
/// live PINE IPC control (Pause, Resume, Reset, SaveState, LoadState, Status).
/// Delivers 100% native GPU speed (zero GPU->RAM->HTTP copy) under the PS5 UI.
/// </summary>
public sealed class Pcsx2Engine : IEmulatorEngine, IDisposable
{
    private const int PinePort = 28011;
    private const byte PineOk = 0x00;
    // Official PCSX2 PINE IPC opcodes (https://pcsx2.github.io/pine/)
    private const byte MsgVersion = 0x08;
    private const byte MsgSaveState = 0x09;
    private const byte MsgLoadState = 0x0A;
    private const byte MsgTitle = 0x0B;
    private const byte MsgId = 0x0C;
    private const byte MsgStatus = 0x0F; // 0 = Running, 1 = Paused, 2 = Shutdown

    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const int VK_F4 = 0x73;      // ToggleSlowMotion
    private const int VK_F6 = 0x75;      // ToggleTurbo
    private const int VK_F10 = 0x79;     // ResetVM
    private const int VK_PRIOR = 0x21;   // PageUp -> IncreaseUpscaleMultiplier
    private const int VK_NEXT = 0x22;    // PageDown -> DecreaseUpscaleMultiplier
    private const int VK_END = 0x23;     // End -> CycleTVShader
    private const int VK_HOME = 0x24;    // Home -> CycleAspectRatio

    private int _liveUpscale = 3;
    private string _liveShader = "none";
    private volatile bool _slowMo;
    private volatile bool _rewindEnabled = false;
    private int _rewindWriteIdx;
    private int _rewindCount;
    private readonly int[] _rewindSlots = [7, 8, 9];
    private CancellationTokenSource? _rewindCts;

    public bool IsSlowMo => _slowMo;
    public bool RewindEnabled { get => _rewindEnabled; set => _rewindEnabled = value; }
    public Func<byte[]>? LiveScreenshotProvider { get; set; }

    private readonly string _repoRoot;
    private readonly object _procLock = new();
    private Process? _proc;
    private IntPtr _embeddedHwnd;
    private volatile bool _paused;
    private volatile bool _turbo;
    private DateTimeOffset _startedAt;

    public event Action<Process>? GameStarted;
    public event Action? GameStopped;
    public IntPtr EmbeddedWindowHandle
    {
        get => _embeddedHwnd;
        set => _embeddedHwnd = value;
    }

    private string _saveStatesDir = "";
    private string _biosDir = "";
    private string _biosFile = "";
    private string _memcardsDir = "";
    private string _snapshotsDir = "";
    private string _cheatsDir = "";
    private int _upscale = 3;
    private bool _frameLimiter = true;
    private double _speedMultiplier = 1.0;
    private string _renderer = "Vulkan";
    private bool _widescreen = true;
    private bool _noInterlacing;
    private bool _fastBoot = true;
    private bool _fullscreen = true;
    private bool _cheats;
    private bool _vsync = true;
    private bool _showFps = true;
    private bool _showResolution = true;
    private int _anisotropy = 16;
    private int _emuVolume = 100;
    private string _customExePath = "";

    private string _title = "";
    private string _serial = "";
    private string _path = "";
    private string _mode = "pcsx2";

    public Pcsx2Engine(string repoRoot)
    {
        _repoRoot = repoRoot;
    }

    public string ExePath => ResolveExePath();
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
    public bool IsPaused => _paused;
    public bool IsTurbo => _turbo;
    public string ActiveTitle => _title;
    public string ActiveSerial => _serial;
    public string ActivePath => _path;

    private string ResolveExePath()
    {
        if (!string.IsNullOrWhiteSpace(_customExePath) && File.Exists(_customExePath))
            return _customExePath;

        string portable = Path.Combine(_repoRoot, "runtime", "pcsx2", "pcsx2-qt.exe");
        if (File.Exists(portable)) return portable;

        string besideApp = Path.Combine(AppContext.BaseDirectory, "runtime", "pcsx2", "pcsx2-qt.exe");
        if (File.Exists(besideApp)) return besideApp;

        return "";
    }

    public void Configure(string saveStatesDir, int upscale, bool frameLimiter, double speedMultiplier = 1.0, string? renderer = "Vulkan")
    {
        if (!string.IsNullOrWhiteSpace(saveStatesDir))
            _saveStatesDir = Path.GetFullPath(saveStatesDir);
        _upscale = Math.Clamp(upscale, 1, 8);
        _frameLimiter = frameLimiter;
        _speedMultiplier = Math.Clamp(speedMultiplier, 0.25, 4.0);
        if (!string.IsNullOrWhiteSpace(renderer))
            _renderer = renderer.Trim();
    }

    public void ConfigureFromConfig(PCS5ConfigData cfg, string cheatsDir)
    {
        Configure(cfg.SavestatesDir, cfg.Upscale, cfg.FrameLimiter, cfg.SpeedMultiplier, cfg.Renderer);
        _biosDir = cfg.BiosDir;
        _biosFile = cfg.BiosFile ?? "";
        _memcardsDir = cfg.MemcardsDir;
        _snapshotsDir = cfg.SnapshotsDir;
        _cheatsDir = cheatsDir;
        _widescreen = cfg.Widescreen;
        _noInterlacing = cfg.NoInterlacing;
        _fastBoot = cfg.FastBoot;
        _fullscreen = cfg.Fullscreen;
        _cheats = cfg.Cheats;
        _vsync = cfg.Vsync;
        _showFps = cfg.ShowFps;
        _showResolution = cfg.ShowResolution;
        _anisotropy = cfg.Anisotropy;
        _emuVolume = cfg.EmuVolume;
        _rewindEnabled = cfg.RewindEnabled;
        _customExePath = "";
    }

    public (bool ok, string error) BootBuiltinDemo()
        => (false, "Demo nativa: use o motor PCS5.Core.");

    public (bool ok, string error) BootElf(string path, string? title = null, string? serial = null)
        => LaunchPcsx2(path, "elf", title ?? Path.GetFileNameWithoutExtension(path), serial ?? "PS2-ELF", isBios: false);

    public (bool ok, string error) BootIso(string path, string? forcedSerial = null, string? title = null)
        => LaunchPcsx2(path, "iso", title ?? Path.GetFileNameWithoutExtension(path), forcedSerial ?? Path.GetFileNameWithoutExtension(path), isBios: false);

    public (bool ok, string error) BootBios(string path)
        => LaunchPcsx2("", "bios", "BIOS PlayStation 2", "BIOS", isBios: true);

    private (bool ok, string error) LaunchPcsx2(string gamePath, string mode, string title, string serial, bool isBios)
    {
        string exe = ResolveExePath();
        if (string.IsNullOrEmpty(exe))
            return (false, "PCSX2 oficial não encontrado em runtime\\pcsx2\\pcsx2-qt.exe. Rode scripts\\fetch-pcsx2.ps1.");

        if (!isBios && (string.IsNullOrWhiteSpace(gamePath) || !File.Exists(gamePath)))
            return (false, $"Arquivo de jogo não encontrado: {gamePath}");

        Stop();
        KillOrphanRuntimePcsx2(exe);
        SyncPortableIni(exe);

        // -batch hides the Qt main GUI completely and runs ONLY the game viewport.
        // We do NOT pass -fullscreen because PS5ConsoleWindow embeds the viewport
        // borderlessly inside its own fullscreen WinForms host panel via SetParent.
        var args = new List<string> { "-batch" };
        if (isBios)
        {
            args.Add("-bios");
        }
        else
        {
            if (_fastBoot) args.Add("-fastboot");
            args.Add("--");
            args.Add($"\"{gamePath}\"");
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = string.Join(' ', args),
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                UseShellExecute = false,
            };

            var p = Process.Start(psi);
            if (p == null)
                return (false, "Falha ao iniciar o motor Vulkan do PCS5.");

            p.EnableRaisingEvents = true;
            p.Exited += (_, _) =>
            {
                _embeddedHwnd = IntPtr.Zero;
                GameStopped?.Invoke();
            };

            lock (_procLock) { _proc = p; }
            _embeddedHwnd = IntPtr.Zero;
            _title = title;
            _serial = string.IsNullOrWhiteSpace(serial) ? "PS2-GAME" : serial;
            _path = gamePath;
            _mode = mode;
            _paused = false;
            _turbo = false;
            _slowMo = false;
            _rewindWriteIdx = 0;
            _rewindCount = 0;
            _liveUpscale = Math.Clamp(_upscale, 1, 6);
            _liveShader = "none";
            _startedAt = DateTimeOffset.UtcNow;

            StartRewindLoop();
            GameStarted?.Invoke(p);
            return (true, "");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao iniciar motor gráfico Vulkan: {ex.Message}");
        }
    }

    private static void KillOrphanRuntimePcsx2(string exePath)
    {
        try
        {
            string fullExe = Path.GetFullPath(exePath);
            foreach (var p in Process.GetProcessesByName("pcsx2-qt"))
            {
                try
                {
                    string? pPath = p.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(pPath) &&
                        string.Equals(Path.GetFullPath(pPath), fullExe, StringComparison.OrdinalIgnoreCase))
                    {
                        p.Kill(entireProcessTree: true);
                        p.WaitForExit(1500);
                    }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
        }
        catch { }
    }

    private void SyncPortableIni(string exePath)
    {
        string pcsx2Dir = Path.GetDirectoryName(exePath)!;
        string portableMarker = Path.Combine(pcsx2Dir, "portable.ini");
        if (!File.Exists(portableMarker))
            File.WriteAllText(portableMarker, "", Encoding.ASCII);

        string inisDir = Path.Combine(pcsx2Dir, "inis");
        Directory.CreateDirectory(inisDir);

        if (!string.IsNullOrWhiteSpace(_biosDir)) Directory.CreateDirectory(_biosDir);
        if (!string.IsNullOrWhiteSpace(_memcardsDir)) Directory.CreateDirectory(_memcardsDir);
        if (!string.IsNullOrWhiteSpace(_saveStatesDir)) Directory.CreateDirectory(_saveStatesDir);
        if (!string.IsNullOrWhiteSpace(_snapshotsDir)) Directory.CreateDirectory(_snapshotsDir);
        if (!string.IsNullOrWhiteSpace(_cheatsDir)) Directory.CreateDirectory(_cheatsDir);

        // Map PCS5 renderer selection to official PCSX2 GSRendererType codes.
        // Vulkan (14) is default/fastest on NVIDIA GTX 1650!
        int gsRenderer = _renderer.Trim() switch
        {
            "Vulkan" or "VK" => 14,
            "Direct3D 12" or "DX12" => 15,
            "Direct3D 11" or "DX11" => 3,
            "OpenGL" or "OGL" => 12,
            "Software" or "SW" => 13,
            _ => 14, // Vulkan default
        };

        string iniPath = Path.Combine(inisDir, "PCSX2.ini");
        var sections = ParseIni(iniPath);

        void Set(string sec, string key, string val)
        {
            if (!sections.TryGetValue(sec, out var dict))
            {
                dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                sections[sec] = dict;
            }
            dict[key] = val;
        }

        void SetIfMissing(string sec, string key, string val)
        {
            if (!sections.TryGetValue(sec, out var dict))
            {
                dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                sections[sec] = dict;
            }
            if (!dict.ContainsKey(key))
                dict[key] = val;
        }

        Set("UI", "SettingsVersion", "1");
        Set("UI", "SetupWizardIncomplete", "false");
        Set("UI", "ConfirmShutdown", "false");
        Set("UI", "StartFullscreen", "false"); // Hosted inside PCS5.exe (supports both Windowed & Fullscreen!)
        Set("UI", "RenderToSeparateWindow", "true"); // Pure game viewport only — ZERO menu bar, toolbar, or status bar!
        Set("UI", "HideMainWindowWhenRunning", "true");
        Set("UI", "ShowToolbar", "false");
        Set("UI", "ShowStatusBar", "false");
        Set("UI", "HideMouseCursor", "true");
        Set("UI", "DisableWindowResize", "false");
        Set("UI", "InhibitScreensaver", "true");
        Set("UI", "PauseOnFocusLoss", "true"); // Native zero-glitch pause when PS5 Control Center opens!

        Set("AutoUpdater", "CheckAtStartup", "false");

        // CRITICAL: Unbind ESC / Shutdown / PauseMenu hotkeys inside PCSX2 so pressing ESC
        // opens our PS5 Control Center instead of shutting down the game!
        Set("Hotkeys", "OpenPauseMenu", "");
        Set("Hotkeys", "Shutdown", "");
        Set("Hotkeys", "ToggleFullscreen", "");
        // Official PCSX2 v2.8.2 hotkey names (verified from pcsx2-qt.exe)
        // Pause is handled 100% natively by PauseOnFocusLoss = true (zero double-toggle bugs!)
        Set("Hotkeys", "TogglePause", "");
        Set("Hotkeys", "ToggleSlowMotion", "Keyboard/F4");
        Set("Hotkeys", "ToggleTurbo", "Keyboard/F6");
        Set("Hotkeys", "ResetVM", "Keyboard/F10");
        Set("Hotkeys", "IncreaseUpscaleMultiplier", "Keyboard/PageUp");
        Set("Hotkeys", "DecreaseUpscaleMultiplier", "Keyboard/PageDown");
        Set("Hotkeys", "CycleAspectRatio", "Keyboard/Home");
        Set("Hotkeys", "CycleTVShader", "Keyboard/End");

        Set("Folders", "Bios", _biosDir);
        Set("Folders", "MemoryCards", _memcardsDir);
        Set("Folders", "Savestates", _saveStatesDir);
        Set("Folders", "Snapshots", _snapshotsDir);
        Set("Folders", "Cheats", _cheatsDir);

        // Respect the BIOS chosen by the user in PCS5 Settings; fall back to the first valid 4MB/2MB .bin.
        if (!string.IsNullOrWhiteSpace(_biosDir) && Directory.Exists(_biosDir))
        {
            string? biosFile = null;
            if (!string.IsNullOrWhiteSpace(_biosFile))
            {
                string candidate = Path.IsPathRooted(_biosFile) ? _biosFile : Path.Combine(_biosDir, _biosFile);
                if (File.Exists(candidate))
                    biosFile = Path.GetFileName(candidate);
            }
            biosFile ??= Directory.GetFiles(_biosDir, "*.bin", SearchOption.TopDirectoryOnly)
                .Select(p => new FileInfo(p))
                .Where(fi => fi.Length is 4 * 1024 * 1024 or 2 * 1024 * 1024)
                .OrderByDescending(fi => fi.Length)
                .Select(fi => fi.Name)
                .FirstOrDefault();
            if (!string.IsNullOrEmpty(biosFile))
                Set("Filenames", "BIOS", biosFile);
        }

        Set("PINE", "Enabled", "true");
        Set("PINE", "Slot", PinePort.ToString());
        Set("EmuCore", "EnablePINE", "true");
        Set("EmuCore", "PINESlot", PinePort.ToString());

        // Core PCS5-owned graphics & emulation keys ALWAYS sync from pcs5-config.json
        // so PCSX2.ini never gets stuck on stale 1x/4:3 values!
        Set("EmuCore", "EnableWideScreenPatches", _widescreen ? "true" : "false");
        Set("EmuCore", "EnableNoInterlacingPatches", _noInterlacing ? "true" : "false");
        Set("EmuCore", "EnableCheats", _cheats ? "true" : "false");
        Set("EmuCore", "EnableFastBoot", _fastBoot ? "true" : "false");
        // Always keep PCSX2's built-in Discord RPC disabled so it never hijacks PCS5's presence!
        Set("EmuCore", "EnableDiscordPresence", "false");

        Set("EmuCore/GS", "Renderer", gsRenderer.ToString());
        Set("EmuCore/GS", "upscale_multiplier", Math.Clamp(_upscale, 1, 8).ToString());
        Set("EmuCore/GS", "MaxAnisotropy", _anisotropy.ToString());
        Set("EmuCore/GS", "VsyncEnable", _vsync ? "1" : "0");
        Set("EmuCore/GS", "FrameLimitEnable", _frameLimiter ? "true" : "false");

        // Advanced INI-only settings use SetIfMissing so fine-grained user tweaks in Settings
        // persist while fresh installs get full PS5 Remaster quality out of the box.
        SetIfMissing("EmuCore/GS", "AspectRatio", _widescreen ? "16:9" : "4:3");
        SetIfMissing("EmuCore/GS", "filter", "2");
        SetIfMissing("EmuCore/GS", "TriFilter", "-1");
        SetIfMissing("EmuCore/GS", "hw_mipmap", "true");
        SetIfMissing("EmuCore/GS", "HWAA", "0");
        SetIfMissing("EmuCore/GS", "texture_preloading", "2");
        SetIfMissing("EmuCore/GS", "dithering_ps2", "2");
        SetIfMissing("EmuCore/GS", "accurate_blending_unit", "2");
        SetIfMissing("EmuCore/GS", "linear_present_mode", "2");
        SetIfMissing("EmuCore/GS", "LoadTextureReplacements", "true");
        SetIfMissing("EmuCore/GS", "LoadTextureReplacementsAsync", "true");
        SetIfMissing("EmuCore/GS", "CASMode", "2");
        SetIfMissing("EmuCore/GS", "CASSharpness", "50");
        SetIfMissing("EmuCore/GS", "UserHacks", "false");
        SetIfMissing("EmuCore/GS", "OsdShowFPS", _showFps ? "true" : "false");
        SetIfMissing("EmuCore/GS", "OsdShowResolution", _showResolution ? "true" : "false");
        SetIfMissing("EmuCore/GS", "OsdShowMessages", "false");
        SetIfMissing("EmuCore/GS", "OsdMessagesPos", "0");
        SetIfMissing("EmuCore/GS", "OsdPerformancePos", "3");
        SetIfMissing("EmuCore/GS", "OsdScale", "100");
        SetIfMissing("EmuCore/GS", "OsdMargin", "10");
        SetIfMissing("EmuCore/GS", "fxaa", "true");
        SetIfMissing("EmuCore/GS", "pcrtc_antiblur", "true");
        SetIfMissing("EmuCore/GS", "DisableShaderCache", "false");

        SetIfMissing("SPU2/Output", "OutputVolume", Math.Clamp(_emuVolume, 0, 100).ToString());
        SetIfMissing("SPU2/Output", "SynchMode", "0"); // TimeStretch default, respects user INI override

        // Use SDL2 exclusively for controllers (prevents SDL + XInput double-input on GameSir/Xbox/DualSense!).
        Set("InputSources", "SDL", "true");
        Set("InputSources", "XInput", "false");
        Set("InputSources", "DInput", "false");
        Set("InputSources", "SDLControllerEnhancedMode", "true");

        BindDefaultSdlPad(sections, "Pad1", "SDL-0");
        if (NetplayPad2KeyboardMode)
            BindNetplayKeyboardPad2(sections);
        else
            BindDefaultSdlPad(sections, "Pad2", "SDL-1");

        WriteIni(iniPath, sections);
    }

    public bool NetplayPad2KeyboardMode { get; private set; }
    private uint _prevPad2Keys;
    private readonly object _pad2Lock = new();

    private static readonly (int Bit, int Vk, string KeyName, string PadKey)[] NetplayPad2Map =
    {
        (0,  0x4E, "N", "Select"),
        (1,  0x32, "2", "L3"),
        (2,  0x34, "4", "R3"),
        (3,  0x42, "B", "Start"),
        (4,  0x54, "T", "Up"),
        (5,  0x48, "H", "Right"),
        (6,  0x47, "G", "Down"),
        (7,  0x46, "F", "Left"),
        (8,  0x31, "1", "L2"),
        (9,  0x33, "3", "R2"),
        (10, 0x51, "Q", "L1"),
        (11, 0x45, "E", "R1"),
        (12, 0x56, "V", "Triangle"),
        (13, 0x58, "X", "Circle"),
        (14, 0x5A, "Z", "Cross"),
        (15, 0x43, "C", "Square"),
        // Analog sticks (bits 16..23)
        (16, 0x49, "I", "LUp"),
        (17, 0x4B, "K", "LDown"),
        (18, 0x4A, "J", "LLeft"),
        (19, 0x4C, "L", "LRight"),
        (20, 0x35, "5", "RUp"),
        (21, 0x36, "6", "RDown"),
        (22, 0x37, "7", "RLeft"),
        (23, 0x38, "8", "RRight"),
    };

    private static void BindNetplayKeyboardPad2(Dictionary<string, Dictionary<string, string>> sections)
    {
        if (!sections.TryGetValue("Pad2", out var pad))
        {
            pad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            sections["Pad2"] = pad;
        }
        pad["Type"] = "DualShock2";
        foreach (var item in NetplayPad2Map)
            pad[item.PadKey] = $"Keyboard/{item.KeyName}";
        pad["Deadzone"] = "0.150000";
        pad["AxisScale"] = "1.330000";
    }

    public void SetNetplayPad2Mode(bool enabled)
    {
        NetplayPad2KeyboardMode = enabled;
        if (!enabled) ReleaseAllRemotePad2Keys();
        try
        {
            string iniPath = GetIniPath();
            var sections = ParseIni(iniPath);
            if (enabled)
            {
                BindNetplayKeyboardPad2(sections);
            }
            else
            {
                if (sections.TryGetValue("Pad2", out var pad)) pad.Clear();
                BindDefaultSdlPad(sections, "Pad2", "SDL-1");
            }
            WriteIni(iniPath, sections);
        }
        catch { }
    }

    public object GetLocalMultiplayerConfig()
    {
        var sections = ParseIni(GetIniPath());
        string DetectMode(string padSec, string defaultSdl)
        {
            if (!sections.TryGetValue(padSec, out var pad)) return defaultSdl;
            string type = pad.TryGetValue("Type", out var t) ? t : "DualShock2";
            if (type.Equals("None", StringComparison.OrdinalIgnoreCase)) return "none";
            string cross = pad.TryGetValue("Cross", out var c) ? c : "";
            if (cross.StartsWith("Keyboard/", StringComparison.OrdinalIgnoreCase)) return "keyboard";
            if (cross.StartsWith("SDL-0/", StringComparison.OrdinalIgnoreCase)) return "sdl0";
            if (cross.StartsWith("SDL-1/", StringComparison.OrdinalIgnoreCase)) return "sdl1";
            return defaultSdl;
        }
        bool mt1 = sections.TryGetValue("Pad", out var pSec) && pSec.TryGetValue("MultitapPort1", out var m1) && m1.Equals("true", StringComparison.OrdinalIgnoreCase);
        bool mt2 = sections.TryGetValue("Pad", out var pSec2) && pSec2.TryGetValue("MultitapPort2", out var m2) && m2.Equals("true", StringComparison.OrdinalIgnoreCase);
        return new
        {
            ok = true,
            pad1 = DetectMode("Pad1", "sdl0"),
            pad2 = DetectMode("Pad2", "sdl1"),
            multitapPort1 = mt1,
            multitapPort2 = mt2,
        };
    }

    public object ConfigureLocalMultiplayer(string pad1Mode, string pad2Mode, bool multitapPort1, bool multitapPort2)
    {
        string iniPath = GetIniPath();
        var sections = ParseIni(iniPath);

        void ApplyPadMode(string padSec, string mode, string fallbackDev)
        {
            if (!sections.TryGetValue(padSec, out var pad))
            {
                pad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                sections[padSec] = pad;
            }
            pad.Clear();
            switch ((mode ?? "").Trim().ToLowerInvariant())
            {
                case "none":
                    pad["Type"] = "None";
                    break;
                case "keyboard":
                    if (padSec == "Pad1")
                    {
                        pad["Type"] = "DualShock2";
                        pad["Up"] = "Keyboard/W"; pad["Down"] = "Keyboard/S"; pad["Left"] = "Keyboard/A"; pad["Right"] = "Keyboard/D";
                        pad["LUp"] = "Keyboard/W"; pad["LDown"] = "Keyboard/S"; pad["LLeft"] = "Keyboard/A"; pad["LRight"] = "Keyboard/D";
                        pad["Cross"] = "Keyboard/K"; pad["Circle"] = "Keyboard/L"; pad["Square"] = "Keyboard/J"; pad["Triangle"] = "Keyboard/I";
                        pad["L1"] = "Keyboard/Q"; pad["R1"] = "Keyboard/E"; pad["L2"] = "Keyboard/1"; pad["R2"] = "Keyboard/3";
                        pad["Start"] = "Keyboard/Return"; pad["Select"] = "Keyboard/Backspace";
                        pad["Deadzone"] = "0.150000"; pad["AxisScale"] = "1.330000";
                    }
                    else
                    {
                        BindNetplayKeyboardPad2(sections);
                    }
                    break;
                case "sdl0":
                    BindDefaultSdlPad(sections, padSec, "SDL-0");
                    break;
                case "sdl1":
                    BindDefaultSdlPad(sections, padSec, "SDL-1");
                    break;
                default:
                    BindDefaultSdlPad(sections, padSec, fallbackDev);
                    break;
            }
        }

        ApplyPadMode("Pad1", pad1Mode, "SDL-0");
        ApplyPadMode("Pad2", pad2Mode, "SDL-1");

        if (!sections.TryGetValue("Pad", out var padGlobal))
        {
            padGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            sections["Pad"] = padGlobal;
        }
        padGlobal["MultitapPort1"] = multitapPort1 ? "true" : "false";
        padGlobal["MultitapPort2"] = multitapPort2 ? "true" : "false";

        if (multitapPort1 || multitapPort2)
        {
            BindDefaultSdlPad(sections, "Pad3", "SDL-2");
            BindDefaultSdlPad(sections, "Pad4", "SDL-3");
        }

        WriteIni(iniPath, sections);
        return GetLocalMultiplayerConfig();
    }

    public void ApplyRemotePad2State(ushort mask, byte lx, byte ly, byte rx, byte ry)
    {
        if (!IsRunning) return;
        IntPtr target = ResolveGameInputHwnd();
        if (target == IntPtr.Zero) return;

        uint next = mask;
        if (ly < 84) next |= 1u << 16;
        if (ly > 172) next |= 1u << 17;
        if (lx < 84) next |= 1u << 18;
        if (lx > 172) next |= 1u << 19;
        if (ry < 84) next |= 1u << 20;
        if (ry > 172) next |= 1u << 21;
        if (rx < 84) next |= 1u << 22;
        if (rx > 172) next |= 1u << 23;

        lock (_pad2Lock)
        {
            uint diff = next ^ _prevPad2Keys;
            if (diff == 0) return;
            for (int i = 0; i < NetplayPad2Map.Length; i++)
            {
                uint bit = 1u << NetplayPad2Map[i].Bit;
                if ((diff & bit) == 0) continue;
                bool down = (next & bit) != 0;
                PostKeyTransition(target, NetplayPad2Map[i].Vk, down);
            }
            _prevPad2Keys = next;
        }
    }

    public void ReleaseAllRemotePad2Keys()
    {
        lock (_pad2Lock)
        {
            if (_prevPad2Keys == 0) return;
            IntPtr target = ResolveGameInputHwnd();
            if (target != IntPtr.Zero)
            {
                for (int i = 0; i < NetplayPad2Map.Length; i++)
                {
                    uint bit = 1u << NetplayPad2Map[i].Bit;
                    if ((_prevPad2Keys & bit) != 0)
                        PostKeyTransition(target, NetplayPad2Map[i].Vk, false);
                }
            }
            _prevPad2Keys = 0;
        }
    }

    public void ApplyRemotePad1Button(string button, bool pressed)
    {
        if (!IsRunning) return;
        IntPtr target = ResolveGameInputHwnd();
        if (target == IntPtr.Zero) return;

        switch (button.ToUpperInvariant())
        {
            case "UP":       PostKeyTransition(target, 0x26, pressed); break; // Up (DPad)
            case "DOWN":     PostKeyTransition(target, 0x28, pressed); break; // Down
            case "LEFT":     PostKeyTransition(target, 0x25, pressed); break; // Left
            case "RIGHT":    PostKeyTransition(target, 0x27, pressed); break; // Right
            case "LUP":      PostKeyTransition(target, 0x57, pressed); break; // W (Left Stick)
            case "LDOWN":    PostKeyTransition(target, 0x53, pressed); break; // S
            case "LLEFT":    PostKeyTransition(target, 0x41, pressed); break; // A
            case "LRIGHT":   PostKeyTransition(target, 0x44, pressed); break; // D
            case "RUP":      PostKeyTransition(target, 0x68, pressed); break; // Numpad8 (Right Stick)
            case "RDOWN":    PostKeyTransition(target, 0x62, pressed); break; // Numpad2
            case "RLEFT":    PostKeyTransition(target, 0x64, pressed); break; // Numpad4
            case "RRIGHT":   PostKeyTransition(target, 0x66, pressed); break; // Numpad6
            case "CROSS":    PostKeyTransition(target, 0x4B, pressed); break; // K
            case "CIRCLE":   PostKeyTransition(target, 0x4C, pressed); break; // L
            case "SQUARE":   PostKeyTransition(target, 0x4A, pressed); break; // J
            case "TRIANGLE": PostKeyTransition(target, 0x49, pressed); break; // I
            case "L1":       PostKeyTransition(target, 0x51, pressed); break; // Q
            case "R1":       PostKeyTransition(target, 0x45, pressed); break; // E
            case "L2":       PostKeyTransition(target, 0x31, pressed); break; // 1
            case "R2":       PostKeyTransition(target, 0x33, pressed); break; // 3
            case "L3":       PostKeyTransition(target, 0x32, pressed); break; // 2
            case "R3":       PostKeyTransition(target, 0x34, pressed); break; // 4
            case "START":    PostKeyTransition(target, 0x0D, pressed); break; // Return
            case "SELECT":   PostKeyTransition(target, 0x08, pressed); break; // Backspace
        }
    }

    private IntPtr ResolveGameInputHwnd()
    {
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
        return target;
    }

    private static void PostKeyTransition(IntPtr target, int vk, bool down)
    {
        uint scan = MapVirtualKey((uint)vk, 0 /* MAPVK_VK_TO_VSC */);
        IntPtr lParam = down
            ? (IntPtr)((scan << 16) | 1u)
            : (IntPtr)((scan << 16) | 0xC0000001u);
        PostMessage(target, down ? WM_KEYDOWN : WM_KEYUP, (IntPtr)vk, lParam);
    }

    private static void BindDefaultSdlPad(Dictionary<string, Dictionary<string, string>> sections, string padSec, string dev)
    {
        if (!sections.TryGetValue(padSec, out var pad))
        {
            pad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            sections[padSec] = pad;
        }
        pad["Type"] = "DualShock2";
        if (pad.ContainsKey("Cross")) return;

        pad["Up"] = $"{dev}/DPadUp";
        pad["Right"] = $"{dev}/DPadRight";
        pad["Down"] = $"{dev}/DPadDown";
        pad["Left"] = $"{dev}/DPadLeft";
        pad["Triangle"] = $"{dev}/Y";
        pad["Circle"] = $"{dev}/B";
        pad["Cross"] = $"{dev}/A";
        pad["Square"] = $"{dev}/X";
        pad["Select"] = $"{dev}/Back";
        pad["Start"] = $"{dev}/Start";
        pad["L1"] = $"{dev}/LeftShoulder";
        pad["L2"] = $"{dev}/+LeftTrigger";
        pad["R1"] = $"{dev}/RightShoulder";
        pad["R2"] = $"{dev}/+RightTrigger";
        pad["L3"] = $"{dev}/LeftStick";
        pad["R3"] = $"{dev}/RightStick";
        pad["LUp"] = $"{dev}/-LeftY";
        pad["LRight"] = $"{dev}/+LeftX";
        pad["LDown"] = $"{dev}/+LeftY";
        pad["LLeft"] = $"{dev}/-LeftX";
        pad["RUp"] = $"{dev}/-RightY";
        pad["RRight"] = $"{dev}/+RightX";
        pad["RDown"] = $"{dev}/+RightY";
        pad["RLeft"] = $"{dev}/-RightX";
        pad["LargeMotor"] = $"{dev}/LargeMotor";
        pad["SmallMotor"] = $"{dev}/SmallMotor";
        pad["Deadzone"] = "0.150000";
        pad["AxisScale"] = "1.330000";
    }

    public string GetIniPath()
    {
        string exe = ResolveExePath();
        string baseDir = !string.IsNullOrEmpty(exe)
            ? Path.GetDirectoryName(exe)!
            : Path.Combine(_repoRoot, "runtime", "pcsx2");
        string inisDir = Path.Combine(baseDir, "inis");
        Directory.CreateDirectory(inisDir);
        return Path.Combine(inisDir, "PCSX2.ini");
    }

    public Dictionary<string, Dictionary<string, string>> ReadAllIniSettings()
    {
        string exe = ResolveExePath();
        if (!string.IsNullOrEmpty(exe) && !File.Exists(GetIniPath()))
            SyncPortableIni(exe);
        return ParseIni(GetIniPath());
    }

    public void ApplyIniKey(string section, string key, string value)
    {
        if (string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(key)) return;
        string iniPath = GetIniPath();
        var sections = ParseIni(iniPath);
        if (!sections.TryGetValue(section, out var dict))
        {
            dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            sections[section] = dict;
        }
        dict[key] = value;
        WriteIni(iniPath, sections);
    }

    public void ApplyIniBatch(string section, Dictionary<string, string> entries)
    {
        if (string.IsNullOrWhiteSpace(section) || entries.Count == 0) return;
        string iniPath = GetIniPath();
        var sections = ParseIni(iniPath);
        if (!sections.TryGetValue(section, out var dict))
        {
            dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            sections[section] = dict;
        }
        foreach (var (k, v) in entries)
        {
            if (!string.IsNullOrWhiteSpace(k))
                dict[k] = v;
        }
        WriteIni(iniPath, sections);
    }

    private static Dictionary<string, Dictionary<string, string>> ParseIni(string path)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return result;
        string current = "";
        foreach (string rawLine in File.ReadAllLines(path))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith(';')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                current = line[1..^1].Trim();
                if (!result.ContainsKey(current))
                    result[current] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq > 0 && !string.IsNullOrEmpty(current))
            {
                string k = line[..eq].Trim();
                string v = line[(eq + 1)..].Trim();
                result[current][k] = v;
            }
        }
        return result;
    }

    private static readonly Dictionary<string, string> Pad1RemoteKeyboardMirror = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Up"] = "Keyboard/Up",
        ["Down"] = "Keyboard/Down",
        ["Left"] = "Keyboard/Left",
        ["Right"] = "Keyboard/Right",
        ["LUp"] = "Keyboard/W",
        ["LDown"] = "Keyboard/S",
        ["LLeft"] = "Keyboard/A",
        ["LRight"] = "Keyboard/D",
        ["RUp"] = "Keyboard/Numpad8",
        ["RDown"] = "Keyboard/Numpad2",
        ["RLeft"] = "Keyboard/Numpad4",
        ["RRight"] = "Keyboard/Numpad6",
        ["Cross"] = "Keyboard/K",
        ["Circle"] = "Keyboard/L",
        ["Square"] = "Keyboard/J",
        ["Triangle"] = "Keyboard/I",
        ["L1"] = "Keyboard/Q",
        ["R1"] = "Keyboard/E",
        ["L2"] = "Keyboard/1",
        ["R2"] = "Keyboard/3",
        ["L3"] = "Keyboard/2",
        ["R3"] = "Keyboard/4",
        ["Start"] = "Keyboard/Return",
        ["Select"] = "Keyboard/Backspace"
    };

    private static void WriteIni(string path, Dictionary<string, Dictionary<string, string>> sections)
    {
        var sb = new StringBuilder();
        foreach (var (sec, kv) in sections)
        {
            sb.Append('[').Append(sec).AppendLine("]");
            bool isPad1 = sec.Equals("Pad1", StringComparison.OrdinalIgnoreCase);
            foreach (var (k, v) in kv)
            {
                sb.Append(k).Append(" = ").AppendLine(v);
                if (isPad1 && !v.StartsWith("Keyboard/", StringComparison.OrdinalIgnoreCase) &&
                    Pad1RemoteKeyboardMirror.TryGetValue(k, out var kbBind))
                {
                    sb.Append(k).Append(" = ").AppendLine(kbBind);
                }
            }
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    public bool FocusGameWindow()
    {
        if (_embeddedHwnd != IntPtr.Zero)
        {
            SetFocus(_embeddedHwnd);
            return true;
        }
        lock (_procLock)
        {
            if (_proc == null || _proc.HasExited) return false;
            try
            {
                _proc.Refresh();
                IntPtr h = _proc.MainWindowHandle;
                if (h != IntPtr.Zero)
                {
                    ShowWindow(h, 9 /* SW_RESTORE */);
                    SetForegroundWindow(h);
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    private void SendGameKey(int vk)
    {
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

        // Qt6 QWindowsKeyMapper requires the real hardware scan code in lParam!
        uint scan = MapVirtualKey((uint)vk, 0 /* MAPVK_VK_TO_VSC */);
        IntPtr lParamDown = (IntPtr)((scan << 16) | 1u);
        IntPtr lParamUp = (IntPtr)((scan << 16) | 0xC0000001u);

        PostMessage(target, WM_KEYDOWN, (IntPtr)vk, lParamDown);
        Thread.Sleep(35);
        PostMessage(target, WM_KEYUP, (IntPtr)vk, lParamUp);
    }

    private int QueryPineStatusCode()
    {
        var stReply = SendPineRequest([MsgStatus]);
        if (stReply != null && stReply.Length >= 5 && stReply[0] == PineOk)
            return (int)BinaryPrimitives.ReadUInt32LittleEndian(stReply.AsSpan(1, 4));
        return -1;
    }

    public void Pause()
    {
        // PauseOnFocusLoss = true natively pauses PCSX2 when Control Center opens;
        // do not inject conflicting TogglePause hotkeys.
        if (IsRunning) _paused = true;
    }

    public void Resume()
    {
        if (!IsRunning) return;
        _paused = false;
        FocusGameWindow();
    }

    public void ApplyLiveUpscale(int targetUpscale)
    {
        int clamped = Math.Clamp(targetUpscale, 1, 6);
        _upscale = clamped;
        ApplyIniKey("EmuCore/GS", "upscale_multiplier", clamped.ToString());
        if (!IsRunning) { _liveUpscale = clamped; return; }

        int diff = clamped - _liveUpscale;
        if (diff == 0) return;
        int vk = diff > 0 ? VK_PRIOR : VK_NEXT;
        int steps = Math.Abs(diff);
        for (int i = 0; i < steps; i++)
        {
            SendGameKey(vk);
            Thread.Sleep(25);
        }
        _liveUpscale = clamped;
    }

    public void ApplyLiveVisualFilter(string shader)
    {
        string next = string.IsNullOrWhiteSpace(shader) ? "none" : shader.Trim().ToLowerInvariant();
        var batch = new Dictionary<string, string>();
        if (next == "hd")
        {
            batch["CASMode"] = "1";
            batch["CASSharpness"] = "65";
            batch["ShadeBoost"] = "false";
            batch["TVShader"] = "0";
            batch["fxaa"] = "true";
        }
        else if (next == "hdr")
        {
            batch["CASMode"] = "1";
            batch["CASSharpness"] = "40";
            batch["ShadeBoost"] = "true";
            batch["ShadeBoost_Brightness"] = "54";
            batch["ShadeBoost_Contrast"] = "58";
            batch["ShadeBoost_Saturation"] = "64";
            batch["TVShader"] = "0";
        }
        else if (next == "crt")
        {
            batch["CASMode"] = "0";
            batch["ShadeBoost"] = "false";
            batch["TVShader"] = "1"; // Scanline filter
        }
        else
        {
            batch["CASMode"] = "0";
            batch["ShadeBoost"] = "false";
            batch["TVShader"] = "0";
        }
        ApplyIniBatch("EmuCore/GS", batch);

        if (IsRunning && ((next == "crt" && _liveShader != "crt") || (next != "crt" && _liveShader == "crt")))
        {
            SendGameKey(VK_END);
        }
        _liveShader = next;
    }

    public void CycleLiveAspectRatio(bool widescreen)
    {
        _widescreen = widescreen;
        ApplyIniKey("EmuCore/GS", "AspectRatio", widescreen ? "16:9" : "4:3");
        if (IsRunning) SendGameKey(VK_HOME);
    }

    public void Reset()
    {
        if (!IsRunning) return;
        FocusGameWindow();
        Thread.Sleep(40);
        SendGameKey(VK_F10);
        _paused = false;
    }

    public void SetTurbo(bool enable)
    {
        if (!IsRunning) { _turbo = false; return; }
        if (_turbo != enable)
        {
            SendGameKey(VK_F6);
            _turbo = enable;
        }
    }

    public void SetSlowMotion(bool enable)
    {
        if (!IsRunning) { _slowMo = false; return; }
        if (_slowMo != enable)
        {
            SendGameKey(VK_F4);
            _slowMo = enable;
        }
    }

    private void StartRewindLoop()
    {
        StopRewindLoop();
        _rewindCts = new CancellationTokenSource();
        var ct = _rewindCts.Token;
        _ = Task.Run(async () =>
        {
            // Initial grace period while game boots
            try { await Task.Delay(8000, ct); } catch { return; }
            while (!ct.IsCancellationRequested && IsRunning)
            {
                if (_rewindEnabled && !_paused)
                {
                    int st = QueryPineStatusCode();
                    if (st == 0) // Actively running (not paused)
                    {
                        int slot = _rewindSlots[_rewindWriteIdx % _rewindSlots.Length];
                        if (SendPineSimple(MsgSaveState, (byte)slot))
                        {
                            _rewindWriteIdx++;
                            if (_rewindCount < _rewindSlots.Length) _rewindCount++;
                        }
                    }
                }
                try { await Task.Delay(6000, ct); } catch { break; }
            }
        }, ct);
    }

    private void StopRewindLoop()
    {
        try { _rewindCts?.Cancel(); } catch { }
        try { _rewindCts?.Dispose(); } catch { }
        _rewindCts = null;
    }

    public (bool ok, string message) RewindLastSeconds()
    {
        if (!IsRunning) return (false, "Nenhum jogo rodando.");
        if (!_rewindEnabled) return (false, "Rewind automático está desativado. Ative em Configurações → Emulação se quiser usar.");
        if (_rewindCount <= 0) return (false, "Buffer de Rewind ainda carregando (jogue alguns segundos).");
        int backIdx = (_rewindWriteIdx - 1 + _rewindSlots.Length) % _rewindSlots.Length;
        int slot = _rewindSlots[backIdx];
        if (SendPineSimple(MsgLoadState, (byte)slot))
        {
            if (_rewindCount > 1)
            {
                _rewindWriteIdx = backIdx;
                _rewindCount--;
            }
            return (true, $"⏪ Voltou no tempo (Slot Rewind {slot + 1})!");
        }
        return (false, "PINE não respondeu ao Rewind.");
    }

    public void Stop()
    {
        StopRewindLoop();
        Process? p;
        lock (_procLock)
        {
            p = _proc;
            _proc = null;
        }
        if (p != null)
        {
            try
            {
                if (!p.HasExited)
                {
                    p.CloseMainWindow();
                    if (!p.WaitForExit(1500))
                        p.Kill(entireProcessTree: true);
                }
            }
            catch { }
            finally
            {
                try { p.Dispose(); } catch { }
            }
        }
        _embeddedHwnd = IntPtr.Zero;
        _paused = false;
        _turbo = false;
        GameStopped?.Invoke();
    }

    public bool IsPineConnected()
    {
        if (!IsRunning) return false;
        var reply = SendPineRequest([MsgStatus]);
        return reply != null && reply.Length >= 5 && reply[0] == PineOk;
    }

    public TelemetrySnapshot GetTelemetrySnapshot()
    {
        bool running = IsRunning;
        string serial = _serial;
        string title = _title;
        bool paused = _paused;

        if (running)
        {
            var stReply = SendPineRequest([MsgStatus]);
            if (stReply != null && stReply.Length >= 5 && stReply[0] == PineOk)
            {
                uint st = BinaryPrimitives.ReadUInt32LittleEndian(stReply.AsSpan(1, 4));
                paused = st == 1;
                _paused = paused;
            }
            var idReply = SendPineRequest([MsgId]);
            if (idReply != null && idReply.Length >= 5 && idReply[0] == PineOk)
            {
                int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(idReply.AsSpan(1, 4));
                if (len > 0 && 5 + len <= idReply.Length)
                {
                    string s = Encoding.UTF8.GetString(idReply, 5, len).TrimEnd('\0');
                    if (!string.IsNullOrWhiteSpace(s)) { serial = s; _serial = s; }
                }
            }
        }

        string rendererLabel = $"PCS5 GPU Engine ({(_renderer == "Software" ? "Software" : (_renderer == "OpenGL" ? "OpenGL 4.6" : "Vulkan 1.3"))})";

        return new TelemetrySnapshot
        {
            Running = running,
            Paused = paused,
            Mode = "pcsx2-native",
            Title = title,
            Serial = serial,
            FilePath = _path,
            Fps = running ? 60.0 : 0,
            Width = 640 * Math.Clamp(_upscale, 1, 6),
            Height = 448 * Math.Clamp(_upscale, 1, 6),
            Upscale = _upscale,
            ElapsedSeconds = running ? (int)(DateTimeOffset.UtcNow - _startedAt).TotalSeconds : 0,
            ActiveRenderer = rendererLabel,
            Turbo = _turbo,
            KernelLog = [$"Motor gráfico PCS5 ativo ({rendererLabel})", $"Jogo: {title} ({serial})"],
        };
    }

    public (int Width, int Height, byte[] Rgba) SnapshotFramebuffer()
        => (640, 448, new byte[640 * 448 * 4]);

    public byte[] ExportPng()
    {
        if (LiveScreenshotProvider != null)
        {
            try
            {
                byte[] png = LiveScreenshotProvider();
                if (png.Length > 0) return png;
            }
            catch { }
        }
        return Array.Empty<byte>();
    }

    public void SetPadState(ushort mask, byte lx, byte ly, byte rx, byte ry)
    {
        // Official PCSX2 reads DualSense / DualShock / Xbox controllers directly via SDL2/XInput with zero latency!
    }

    public string GetSaveStatePath(int slot, string? serialOverride = null)
    {
        string s = string.IsNullOrWhiteSpace(serialOverride) ? (_serial.Length > 0 ? _serial : "PCS5-DISC") : serialOverride;
        return Path.Combine(_saveStatesDir, $"{s}.{slot:00}.p2s");
    }

    public (bool ok, string path, string error) SaveState(int slot)
    {
        if (!IsRunning) return (false, "", "Nenhum jogo ativo no PCSX2.");
        bool ok = SendPineSimple(MsgSaveState, (byte)Math.Clamp(slot, 0, 9));
        return ok
            ? (true, GetSaveStatePath(slot), "")
            : (false, "", "PINE IPC não respondeu ao salvar estado (aguarde o jogo carregar).");
    }

    public (bool ok, string error) LoadState(int slot)
    {
        if (!IsRunning) return (false, "Nenhum jogo ativo no PCSX2.");
        bool ok = SendPineSimple(MsgLoadState, (byte)Math.Clamp(slot, 0, 9));
        return ok
            ? (true, "")
            : (false, "PINE IPC não respondeu ao carregar estado.");
    }

    private bool SendPineSimple(params byte[] payload)
    {
        var reply = SendPineRequest(payload);
        return reply != null && reply.Length >= 1 && reply[0] == PineOk;
    }

    private static byte[]? SendPineRequest(byte[] payload)
    {
        try
        {
            using var client = new TcpClient();
            var connectTask = client.ConnectAsync("127.0.0.1", PinePort);
            if (!connectTask.Wait(180)) return null;

            client.ReceiveTimeout = 300;
            client.SendTimeout = 300;
            using var stream = client.GetStream();

            int totalLen = 4 + payload.Length;
            byte[] req = new byte[totalLen];
            BinaryPrimitives.WriteInt32LittleEndian(req.AsSpan(0, 4), totalLen);
            Buffer.BlockCopy(payload, 0, req, 4, payload.Length);
            stream.Write(req, 0, req.Length);

            byte[] lenBuf = new byte[4];
            if (!ReadExact(stream, lenBuf, 4)) return null;
            int replyTotal = BinaryPrimitives.ReadInt32LittleEndian(lenBuf);
            if (replyTotal < 5 || replyTotal > 65536) return null;

            int bodyLen = replyTotal - 4;
            byte[] body = new byte[bodyLen];
            if (!ReadExact(stream, body, bodyLen)) return null;
            return body;
        }
        catch
        {
            return null;
        }
    }

    private static bool ReadExact(NetworkStream stream, byte[] buf, int count)
    {
        int read = 0;
        while (read < count)
        {
            int n = stream.Read(buf, read, count - read);
            if (n <= 0) return false;
            read += n;
        }
        return true;
    }

    public void Dispose() => Stop();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);
}
