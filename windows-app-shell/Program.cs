// language: C#, file: windows-app-shell/Program.cs, target: PCS5 Standalone PlayStation 2 Emulator
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PCS5.Core;
using PCS5.Core.Kernel;
using PCS5.Core.Libretro;
using PCS5.Core.State;

namespace PCS5;

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--selftest"))
        {
            return RunSelfTest();
        }

        if (args.Contains("--selftest-lrps2"))
        {
            return RunLrps2SelfTest();
        }

        if (args.Contains("--boot-iso"))
        {
            return RunBootIsoSmoke(args);
        }

        int port = 5252;
        string? captureShotsDir = null;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--port" && int.TryParse(args[i + 1], out int p)) port = p;
            if (args[i] == "--capture-shots") captureShotsDir = args[i + 1];
        }

        string? repoRoot = FindRepoRoot();
        if (repoRoot == null)
        {
            MessageBox.Show("Não foi possível localizar web-ps5-ui\\public.", "PCS5", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        if (args.Contains("--server-only"))
        {
            using var native = new PS2System();
            var dllPath = Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll");
            var dataDir = Path.Combine(repoRoot, "data");
            using var lrps2 = new Lrps2Engine(dllPath,
                systemDir: Path.Combine(dataDir, "libretro", "system"),
                saveDir: Path.Combine(dataDir, "libretro", "saves"));
            using var pcsx2 = new Pcsx2Engine(repoRoot);
            using var srv = new PCS5Server(port, repoRoot, native, lrps2, pcsx2);
            srv.Start();
            Console.WriteLine($"[PCS5] Server-only em {srv.BaseUrl}");
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }

        // Single-instance guard: if PCS5 is already open, focus its window instead of colliding on port 5252
        using var singleInstance = new Mutex(true, @"Local\PCS5_Console_SingleInstance_v1", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            try
            {
                int myPid = Environment.ProcessId;
                foreach (var proc in System.Diagnostics.Process.GetProcessesByName("PCS5"))
                {
                    if (proc.Id != myPid && proc.MainWindowHandle != IntPtr.Zero)
                    {
                        ShowWindow(proc.MainWindowHandle, 9 /* SW_RESTORE */);
                        SetForegroundWindow(proc.MainWindowHandle);
                        break;
                    }
                }
            }
            catch { }
            return 0;
        }

        string crashLogPath = Path.Combine(repoRoot, "data", "logs", "crash.log");
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, ev) => WriteCrashLog(crashLogPath, ev.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
        {
            if (ev.ExceptionObject is Exception ex) WriteCrashLog(crashLogPath, ex);
        };

        ApplicationConfiguration.Initialize();
        Application.Run(new PS5ConsoleWindow(repoRoot, port, captureShotsDir));
        return 0;
    }

    private static void WriteCrashLog(string path, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
        }
        catch { }
    }

    private static int RunBootIsoSmoke(string[] args)
    {
        string? iso = GetArgValue(args, "--boot-iso");
        if (string.IsNullOrWhiteSpace(iso) || !File.Exists(iso))
        {
            Console.Error.WriteLine($"FAIL: --boot-iso path missing or not found: {iso}");
            return 1;
        }

        string? repoRoot = FindRepoRoot();
        string baseDir = repoRoot ?? AppContext.BaseDirectory;
        string dataDir = Path.Combine(baseDir, "data");

        string dllPath = Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll");
        if (!File.Exists(dllPath))
        {
            string repoCandidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "pcs5-core", "native", "win-x64", "pcsx2_libretro.dll"));
            if (File.Exists(repoCandidate)) dllPath = repoCandidate;
        }

        string biosDir = GetArgValue(args, "--bios-dir") ?? Path.Combine(dataDir, "bios");
        string biosFile = GetArgValue(args, "--bios-file") ?? "";

        using var engine = new Lrps2Engine(dllPath,
            systemDir: Path.Combine(dataDir, "libretro", "system"),
            saveDir: Path.Combine(dataDir, "libretro", "saves"),
            biosSourceDirectory: biosDir);

        var bios = Lrps2BiosSetup.EnsureBios(engine.SystemDir, biosDir, biosFile);
        Console.WriteLine($"[boot-iso] BIOS preflight: ok={bios.ok} path={bios.resolvedBiosPath} error={bios.error}");
        if (!bios.ok) return 1;

        engine.Configure(Path.Combine(dataDir, "savestates"), upscale: 1, frameLimiter: false, speedMultiplier: 1.0);

        Console.WriteLine($"[boot-iso] dll={dllPath} exists={File.Exists(dllPath)}");
        Console.WriteLine($"[boot-iso] system_dir={engine.SystemDir}");
        Console.WriteLine($"[boot-iso] save_dir={engine.SaveDir}");
        Console.WriteLine($"[boot-iso] iso={iso}");

        var boot = engine.BootIso(iso, null, Path.GetFileNameWithoutExtension(iso));
        Console.WriteLine($"[boot-iso] boot ok={boot.ok} error={boot.error}");
        Console.WriteLine($"[boot-iso] core_log={engine.CoreLogFilePath}");

        if (!boot.ok)
        {
            foreach (var line in engine.CoreLogLines.TakeLast(80))
                Console.Error.WriteLine($"[boot-iso][core] {line}");
            return 1;
        }

        int observedFrames = 0;
        int nonBlackFrames = 0;
        for (int i = 0; i < 300; i++)
        {
            Thread.Sleep(50);
            var snap = engine.GetTelemetrySnapshot();
            var (w, h, rgba) = engine.SnapshotFramebuffer();
            if (snap.FrameCount > observedFrames)
            {
                observedFrames = (int)snap.FrameCount;
                int sample = 0;
                for (int p = 0; p < rgba.Length; p += 40)
                {
                    if (rgba[p] != 0 || rgba[p + 1] != 0 || rgba[p + 2] != 0) { sample++; if (sample > 10) break; }
                }
                if (sample > 10) nonBlackFrames++;
                Console.WriteLine($"[boot-iso] frame={snap.FrameCount} fps={snap.Fps:F2} size={w}x{h} running={snap.Running}");
            }
            if (observedFrames >= 120) break;
        }

        try { engine.Stop(); } catch (Exception ex) { Console.Error.WriteLine($"[boot-iso] stop: {ex.Message}"); }
        Console.WriteLine($"[boot-iso] RESULT frames={observedFrames} nonBlackFrames={nonBlackFrames}");
        if (observedFrames > 0)
        {
            Console.WriteLine("BOOT_ISO_SMOKE_PASS");
            return 0;
        }

        Console.Error.WriteLine("BOOT_ISO_SMOKE_FAIL: no frames observed");
        return 1;
    }

    private static string? GetArgValue(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }
    private static int RunLrps2SelfTest()
    {
        string dllPath = Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll");
        if (!File.Exists(dllPath))
        {
            // Probe repo-style location when running from build output.
            string repoCandidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "pcs5-core", "native", "win-x64", "pcsx2_libretro.dll"));
            if (File.Exists(repoCandidate))
                dllPath = repoCandidate;
        }

        if (!File.Exists(dllPath))
        {
            Console.WriteLine("SKIP: pcsx2_libretro.dll not found");
            return 2;
        }

        try
        {
            using var core = new LibretroCore(dllPath);
            uint api = core.retro_api_version();
            if (api != LibretroNative.RETRO_API_VERSION)
            {
                Console.Error.WriteLine($"FAIL: unexpected libretro API version {api}");
                return 1;
            }
            Console.WriteLine($"LRPS2 SELFTEST PASS: {core.LibraryName} {core.LibraryVersion}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL: {ex.Message}");
            return 1;
        }
    }

    private static int RunSelfTest()
    {
        try
        {
            using var sys = new PS2System();
            string tempSaves = Path.Combine(Path.GetTempPath(), "pcs5-selftest-saves");
            Directory.CreateDirectory(tempSaves);
            sys.Configure(tempSaves, upscale: 1, frameLimiter: false);

            var (ok, err) = sys.BootBuiltinDemo();
            if (!ok)
            {
                Console.Error.WriteLine($"FAIL BootBuiltinDemo: {err}");
                return 1;
            }
            // Stop background thread to step deterministically
            sys.Stop();
            var elfBytes = BuiltinDemoRom.BuildDemoElf();
            var elfRes = IsoElfLoader.LoadElf(elfBytes, sys.Bus);
            if (!elfRes.Ok)
            {
                Console.Error.WriteLine($"FAIL LoadElf: {elfRes.Error}");
                return 1;
            }
            sys.Cpu.Reset(elfRes.EntryPoint);
            for (int f = 0; f < 30; f++) sys.StepFrameSync();

            var snap = sys.GetTelemetrySnapshot();
            var (w, h, rgba) = sys.Gs.SnapshotFramebuffer();
            int nonZero = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                if (rgba[i] > 10 || rgba[i + 1] > 15 || rgba[i + 2] > 35) nonZero++;
            }

            if (snap.TotalInstructions < 1000 || snap.GifPackets < 20 || snap.DrawCalls < 50 || nonZero < 5000)
            {
                Console.Error.WriteLine($"FAIL Telemetry: insns={snap.TotalInstructions}, gif={snap.GifPackets}, draws={snap.DrawCalls}, litPixels={nonZero}");
                return 1;
            }

            string stateFile = Path.Combine(tempSaves, "test.00.pcs5s");
            SaveStateManager.Save(stateFile, "PCS5-DEMO", sys.Cpu, sys.Bus, sys.Gs, sys.Dmac, sys.Intc);
            uint savedPc = sys.Cpu.Pc;
            sys.Cpu.Pc = 0xDEADBEEF;
            if (!SaveStateManager.Load(stateFile, sys.Cpu, sys.Bus, sys.Gs, sys.Dmac, sys.Intc) || sys.Cpu.Pc != savedPc)
            {
                Console.Error.WriteLine("FAIL SaveState round-trip");
                return 1;
            }

            byte[] png = sys.Gs.ExportPng();
            if (png.Length < 1000 || png[0] != 0x89 || png[1] != (byte)'P')
            {
                Console.Error.WriteLine("FAIL ExportPng");
                return 1;
            }

            Console.WriteLine($"PCS5 SELFTEST PASS: insns={snap.TotalInstructions} gif={snap.GifPackets} draws={snap.DrawCalls} frame={w}x{h} litPixels={nonZero} pngBytes={png.Length}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL Exception: {ex}");
            return 1;
        }
    }

    public static string? FindRepoRoot()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.GetFullPath(baseDir),
            Path.GetFullPath(Path.Combine(baseDir, "..")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..")),
        };
        foreach (string c in candidates)
        {
            if (Directory.Exists(Path.Combine(c, "web-ps5-ui", "public")))
                return c;
        }
        return null;
    }
}

internal sealed class PS5ConsoleWindow : Form
{
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_F9 = 1;
    private const int HOTKEY_SHIFT_TAB = 2;
    private const int HOTKEY_ESC = 3;
    private const int HOTKEY_F11 = 4;
    private const int HOTKEY_F8 = 5;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_F9 = 0x78;
    private const uint VK_TAB = 0x09;
    private const uint VK_ESCAPE = 0x1B;
    private const uint VK_F11 = 0x7A;
    private const uint VK_F8 = 0x77;

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const uint WS_CHILD = 0x40000000;
    private const uint WS_VISIBLE = 0x10000000;
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_CAPTION = 0x00C00000;
    private const uint WS_THICKFRAME = 0x00040000;
    private const uint WS_MINIMIZEBOX = 0x00020000;
    private const uint WS_MAXIMIZEBOX = 0x00010000;
    private const uint WS_SYSMENU = 0x00080000;
    private const uint WS_EX_APPWINDOW = 0x00040000;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool MoveWindow(IntPtr hWnd, int x, int y, int nWidth, int nHeight, bool bRepaint);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_GAMEPAD
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_STATE
    {
        public uint dwPacketNumber;
        public XINPUT_GAMEPAD Gamepad;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "#100")]
    private static extern uint XInputGetStateEx(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput1_3.dll", EntryPoint = "#100")]
    private static extern uint XInputGetStateEx13(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

    private static bool TryReadXInput(uint userIndex, out XINPUT_STATE state)
    {
        try
        {
            return XInputGetStateEx(userIndex, out state) == 0;
        }
        catch
        {
            try { return XInputGetStateEx13(userIndex, out state) == 0; }
            catch
            {
                try { return XInputGetState(userIndex, out state) == 0; }
                catch { state = default; return false; }
            }
        }
    }

    private readonly WebView2 _webView = new();
    private readonly Panel _gameHostPanel = new();
    private readonly System.Windows.Forms.Timer _padMenuTimer = new();
    private bool _padComboHeld;
    private DateTime _lastPadToggleUtc = DateTime.MinValue;
    private bool _rewindComboHeld;
    private bool _escHotkeyRegistered;
    private readonly PS2System _native = new();
    private readonly Lrps2Engine _lrps2;
    private readonly Pcsx2Engine _pcsx2;
    private readonly PCS5Server _server;
    private IntPtr _embeddedGameHwnd;
    private bool _showingGameView;
    private bool _isFullscreen = true;
    private readonly string? _captureShotsDir;

    public PS5ConsoleWindow(string repoRoot, int port, string? captureShotsDir = null)
    {
        _captureShotsDir = captureShotsDir;
        Text = "PCS5 — PlayStation 2 Emulator";
        BackColor = Color.FromArgb(4, 7, 16);
        var initialCfg = new PCS5Storage(repoRoot).LoadConfig();
        _isFullscreen = string.IsNullOrWhiteSpace(_captureShotsDir) && initialCfg.Fullscreen;
        if (_isFullscreen)
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else if (!string.IsNullOrWhiteSpace(_captureShotsDir))
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1600, 900);
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = FormWindowState.Normal;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1280, 720);
        }
        KeyPreview = true;
        ShowInTaskbar = true;

        var dllPath = Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll");
        var dataDir = Path.Combine(repoRoot, "data");
        _lrps2 = new Lrps2Engine(dllPath,
            systemDir: Path.Combine(dataDir, "libretro", "system"),
            saveDir: Path.Combine(dataDir, "libretro", "saves"));
        _pcsx2 = new Pcsx2Engine(repoRoot);
        _pcsx2.LiveScreenshotProvider = CaptureLiveGamePngBytes;
        _pcsx2.GameStarted += OnExternalGameStarted;
        _pcsx2.GameStopped += OnExternalGameStopped;
        _server = new PCS5Server(port, repoRoot, _native, _lrps2, _pcsx2, GetCaptureScreenRect);
        TryApplyIcon(repoRoot);

        _gameHostPanel.Dock = DockStyle.Fill;
        _gameHostPanel.BackColor = Color.Black;
        _gameHostPanel.Visible = false;
        _gameHostPanel.Resize += (_, _) => ResizeEmbeddedGame();
        Controls.Add(_gameHostPanel);

        _webView.Dock = DockStyle.Fill;
        _webView.DefaultBackgroundColor = Color.FromArgb(4, 7, 16);
        Controls.Add(_webView);
        _webView.BringToFront();

        // Poll XInput controller Guide button (Xbox central via XInputGetStateEx #100)
        // + Start+Back / L3+R3 combos at 50ms so the controller toggles the PS5 Control Center
        // seamlessly over the live game AND returns straight back with zero mouse clicks!
        _padMenuTimer.Interval = 50;
        _padMenuTimer.Tick += (_, _) => PollControllerMenuCombo();
        _padMenuTimer.Start();

        Load += OnWindowLoad;
        KeyDown += OnWindowKeyDown;
        FormClosed += OnWindowClosed;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterHotKey(Handle, HOTKEY_F9, MOD_NOREPEAT, VK_F9);
        RegisterHotKey(Handle, HOTKEY_SHIFT_TAB, MOD_SHIFT | MOD_NOREPEAT, VK_TAB);
        RegisterHotKey(Handle, HOTKEY_F11, MOD_NOREPEAT, VK_F11);
        RegisterHotKey(Handle, HOTKEY_F8, MOD_NOREPEAT, VK_F8); // F8 = PS5 Create / Save 30s Clip
    }

    private Rectangle? GetCaptureScreenRect()
    {
        try
        {
            if (IsDisposed || !IsHandleCreated || WindowState == FormWindowState.Minimized) return null;
            Rectangle? rect = null;
            if (InvokeRequired)
            {
                Invoke(new Action(() =>
                {
                    if (_showingGameView && _gameHostPanel.Visible && _gameHostPanel.Width > 0)
                        rect = _gameHostPanel.RectangleToScreen(_gameHostPanel.ClientRectangle);
                }));
            }
            else if (_showingGameView && _gameHostPanel.Visible && _gameHostPanel.Width > 0)
            {
                rect = _gameHostPanel.RectangleToScreen(_gameHostPanel.ClientRectangle);
            }
            return rect;
        }
        catch { return null; }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HOTKEY_F11)
            {
                ToggleFullscreen();
                return;
            }
            if (id == HOTKEY_F8) // F8 = Save Last 30s Clip (PS5 Create)
            {
                _ = Task.Run(async () =>
                {
                    var res = await _server.SaveLast30SecondsClipAsync();
                    string json = System.Text.Json.JsonSerializer.Serialize(res);
                    BeginInvoke(new Action(() =>
                    {
                        _webView.CoreWebView2?.ExecuteScriptAsync($"window.__pcs5OnClipSaved && window.__pcs5OnClipSaved({json});");
                    }));
                });
                return;
            }
            if (id == HOTKEY_F9 || id == HOTKEY_SHIFT_TAB || id == HOTKEY_ESC)
            {
                if (_pcsx2.IsRunning)
                {
                    if (_showingGameView)
                    {
                        ShowUiOverlayForControlCenter();
                    }
                    else
                    {
                        ReturnToEmbeddedGame();
                        _webView.CoreWebView2?.PostWebMessageAsString("close-ingame-cc");
                    }
                    return;
                }
                if (id != HOTKEY_ESC)
                    _webView.CoreWebView2?.PostWebMessageAsString("toggle-cc");
                return;
            }
        }
        base.WndProc(ref m);
    }

    private void TryApplyIcon(string repoRoot)
    {
        try
        {
            var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (exeIcon != null)
            {
                Icon = exeIcon;
                return;
            }
        }
        catch { }

        try
        {
            using var bmp = new Bitmap(64, 64);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bgBrush = new LinearGradientBrush(
                new Rectangle(0, 0, 64, 64),
                Color.FromArgb(6, 12, 28),
                Color.FromArgb(0, 82, 165),
                45f);
            g.FillEllipse(bgBrush, 2, 2, 60, 60);
            using var ringPen = new Pen(Color.FromArgb(88, 196, 255), 3f);
            g.DrawEllipse(ringPen, 3, 3, 58, 58);
            using var font = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Point);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("PCS5", font, Brushes.White, new RectangleF(0, 1, 64, 64), sf);
            Icon = Icon.FromHandle(bmp.GetHicon());
        }
        catch { }
    }

    private async void OnWindowLoad(object? sender, EventArgs e)
    {
        _server.Start();

        string userDataDir = Path.Combine(AppContext.BaseDirectory, "webview-data");
        Directory.CreateDirectory(userDataDir);

        var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
        await _webView.EnsureCoreWebView2Async(env);

        var settings = _webView.CoreWebView2.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.AreDevToolsEnabled = false;

        _webView.CoreWebView2.WebMessageReceived += (_, args) =>
        {
            string msg = args.TryGetWebMessageAsString();
            if (msg == "exit-app") BeginInvoke(Close);
            else if (msg == "toggle-fullscreen") BeginInvoke(ToggleFullscreen);
            else if (msg == "set-fullscreen-true") BeginInvoke(() => ApplyFullscreen(true));
            else if (msg == "set-fullscreen-false") BeginInvoke(() => ApplyFullscreen(false));
            else if (msg == "resume-game") BeginInvoke(ReturnToEmbeddedGame);
        };

        _webView.CoreWebView2.Navigate(_server.BaseUrl);
        _webView.Focus();

        if (!string.IsNullOrWhiteSpace(_captureShotsDir))
        {
            _webView.CoreWebView2.NavigationCompleted += async (_, _) =>
            {
                await RunShowcaseCaptureAsync(_captureShotsDir);
            };
        }
    }

    private bool _captureRan;
    private async Task RunShowcaseCaptureAsync(string outDir)
    {
        if (_captureRan) return;
        _captureRan = true;
        try
        {
            Directory.CreateDirectory(outDir);
            async Task Snap(string name)
            {
                string path = Path.Combine(outDir, name);
                using var fs = File.Create(path);
                await _webView.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            }

            await Task.Delay(2200);
            // 1. Dismiss boot & select first real PS2 game tile on Home
            await _webView.CoreWebView2.ExecuteScriptAsync("if (typeof dismissBoot === 'function') dismissBoot();");
            await Task.Delay(1100);
            await _webView.CoreWebView2.ExecuteScriptAsync("const t = document.querySelectorAll('.game-tile'); if (t.length > 2) t[2].click(); else if (t.length > 1) t[1].click();");
            await Task.Delay(900);
            await Snap("pcs5-home.png");

            // 2. Open 3-column Discord x PS5 Profile Studio
            await _webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('avatar-btn')?.click();");
            await Task.Delay(900);
            await Snap("pcs5-profile.png");
            await _webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('close-profile')?.click();");
            await Task.Delay(400);

            // 3. Open Settings -> Gráficos
            await _webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('btn-settings')?.click();");
            await Task.Delay(500);
            await _webView.CoreWebView2.ExecuteScriptAsync("document.querySelector('#settings-nav button[data-sec=\"graphics\"]')?.click();");
            await Task.Delay(700);
            await Snap("pcs5-settings.png");
            await _webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('close-settings')?.click();");
            await Task.Delay(400);

            // 4. Open Catálogo & Loja PS5
            await _webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('btn-store')?.click();");
            await Task.Delay(1500);
            await Snap("pcs5-store.png");
        }
        catch { }
        finally
        {
            BeginInvoke(Close);
        }
    }

    private void OnExternalGameStarted(System.Diagnostics.Process proc)
    {
        // Keep PCS5 window strictly on top while the backend initializes so ZERO
        // helper/Qt window can ever flash in front of the PS5 UI!
        try { BeginInvoke(() => { TopMost = true; Activate(); }); } catch { }

        _ = Task.Run(async () =>
        {
            IntPtr foundHwnd = IntPtr.Zero;
            for (int attempt = 0; attempt < 240; attempt++)
            {
                try { if (proc.HasExited) break; } catch { break; }

                EnumWindows((hWnd, _) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    GetWindowThreadProcessId(hWnd, out uint pid);
                    if (pid == (uint)proc.Id)
                    {
                        var sb = new System.Text.StringBuilder(128);
                        GetWindowTextW(hWnd, sb, sb.Capacity);
                        string title = sb.ToString();
                        // Immediately hide any Qt main GUI window titled "PCSX2" so it never flashes!
                        if (title.Contains("PCSX2", StringComparison.OrdinalIgnoreCase))
                        {
                            ShowWindow(hWnd, 0 /* SW_HIDE */);
                            return true;
                        }
                        foundHwnd = hWnd;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);

                if (foundHwnd != IntPtr.Zero) break;
                await Task.Delay(35);
            }

            if (IsDisposed) return;

            if (foundHwnd == IntPtr.Zero)
            {
                try { BeginInvoke(() => { TopMost = false; }); } catch { }
                return;
            }

            try
            {
                BeginInvoke(() => EmbedGameWindow(foundHwnd));
            }
            catch { }
        });
    }

    private void EmbedGameWindow(IntPtr gameHwnd)
    {
        if (IsDisposed || gameHwnd == IntPtr.Zero) return;
        _embeddedGameHwnd = gameHwnd;
        _pcsx2.EmbeddedWindowHandle = gameHwnd;

        long style = GetWindowLongPtr(gameHwnd, GWL_STYLE).ToInt64();
        style &= ~(long)(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU | WS_POPUP);
        style |= (long)(WS_CHILD | WS_VISIBLE);
        SetWindowLongPtr(gameHwnd, GWL_STYLE, new IntPtr(style));

        long exStyle = GetWindowLongPtr(gameHwnd, GWL_EXSTYLE).ToInt64();
        exStyle &= ~(long)WS_EX_APPWINDOW;
        SetWindowLongPtr(gameHwnd, GWL_EXSTYLE, new IntPtr(exStyle));

        _gameHostPanel.Visible = true;
        _gameHostPanel.BringToFront();
        SetParent(gameHwnd, _gameHostPanel.Handle);
        SetWindowPos(gameHwnd, IntPtr.Zero, 0, 0, _gameHostPanel.Width, _gameHostPanel.Height,
            SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        TopMost = false;
        _showingGameView = true;
        SetEscHotkey(true);
        SetFocus(gameHwnd);
    }

    private void SetEscHotkey(bool enable)
    {
        if (enable && !_escHotkeyRegistered)
        {
            _escHotkeyRegistered = RegisterHotKey(Handle, HOTKEY_ESC, MOD_NOREPEAT, VK_ESCAPE);
        }
        else if (!enable && _escHotkeyRegistered)
        {
            UnregisterHotKey(Handle, HOTKEY_ESC);
            _escHotkeyRegistered = false;
        }
    }

    private void PollControllerMenuCombo()
    {
        try
        {
            bool anyCombo = false;
            bool anyRewind = false;
            for (uint slot = 0; slot < 4; slot++)
            {
                if (!TryReadXInput(slot, out var st)) continue;
                ushort b = st.Gamepad.wButtons;
                // L2 (LeftTrigger > 180) + Select/Back (0x0020) -> Rewind Last Seconds while playing!
                if (_showingGameView && _pcsx2.IsRunning && st.Gamepad.bLeftTrigger > 180 && (b & 0x0020) != 0 && (b & 0x0010) == 0)
                {
                    anyRewind = true;
                }
                // Xbox Guide / PS Central button (0x0400 via XInputGetStateEx #100)
                // OR Start(0x10)+Back(0x20) OR L3(0x40)+R3(0x80)
                if (((b & 0x0400) != 0) || ((b & 0x0030) == 0x0030) || ((b & 0x00C0) == 0x00C0))
                {
                    anyCombo = true;
                    break;
                }
            }

            if (anyRewind && !_rewindComboHeld)
            {
                _rewindComboHeld = true;
                _ = Task.Run(() =>
                {
                    var rw = _pcsx2.RewindLastSeconds();
                    string msg = System.Text.Json.JsonSerializer.Serialize(rw.message);
                    try { BeginInvoke(() => _webView.CoreWebView2?.ExecuteScriptAsync($"window.ps5OS && window.ps5OS.showToast({msg}, 2400);")); } catch { }
                });
            }
            else if (!anyRewind)
            {
                _rewindComboHeld = false;
            }

            if (anyCombo && !_padComboHeld)
            {
                _padComboHeld = true;
                var nowUtc = DateTime.UtcNow;
                if ((nowUtc - _lastPadToggleUtc).TotalMilliseconds < 350) return;
                _lastPadToggleUtc = nowUtc;

                if (_pcsx2.IsRunning)
                {
                    if (_showingGameView)
                    {
                        ShowUiOverlayForControlCenter();
                    }
                    else
                    {
                        ReturnToEmbeddedGame();
                        _webView.CoreWebView2?.PostWebMessageAsString("close-ingame-cc");
                    }
                }
                else if (IsPcs5Foreground())
                {
                    _webView.CoreWebView2?.PostWebMessageAsString("toggle-cc");
                }
            }
            else if (!anyCombo)
            {
                _padComboHeld = false;
            }
        }
        catch { }
    }

    private bool IsPcs5Foreground()
    {
        try
        {
            if (ContainsFocus) return true;
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            GetWindowThreadProcessId(fg, out uint pid);
            return pid == (uint)Environment.ProcessId;
        }
        catch { return true; }
    }

    private string? CaptureLiveGameBackdropDataUrl()
    {
        try
        {
            if (!_gameHostPanel.Visible || _gameHostPanel.Width < 64 || _gameHostPanel.Height < 64) return null;
            Rectangle rect = _gameHostPanel.RectangleToScreen(_gameHostPanel.ClientRectangle);
            using var bmp = new Bitmap(rect.Width, rect.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(rect.Location, Point.Empty, rect.Size, CopyPixelOperation.SourceCopy);
            }
            using var scaled = new Bitmap(Math.Min(1280, rect.Width), Math.Min(720, rect.Height), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(bmp, 0, 0, scaled.Width, scaled.Height);
            }
            using var ms = new MemoryStream(96 * 1024);
            var codec = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders()
                .FirstOrDefault(c => c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid);
            if (codec != null)
            {
                using var ep = new System.Drawing.Imaging.EncoderParameters(1);
                ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 78L);
                scaled.Save(ms, codec, ep);
            }
            else
            {
                scaled.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            }
            return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch { return null; }
    }

    private void ResizeEmbeddedGame()
    {
        if (_embeddedGameHwnd != IntPtr.Zero && _gameHostPanel.Visible)
        {
            MoveWindow(_embeddedGameHwnd, 0, 0, _gameHostPanel.Width, _gameHostPanel.Height, true);
        }
    }

    private byte[] CaptureLiveGamePngBytes()
    {
        try
        {
            Rectangle? rect = GetCaptureScreenRect();
            if (!rect.HasValue || rect.Value.Width < 64 || rect.Value.Height < 64) return Array.Empty<byte>();
            using var bmp = new Bitmap(rect.Value.Width, rect.Value.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(rect.Value.Location, Point.Empty, rect.Value.Size, CopyPixelOperation.SourceCopy);
            }
            using var ms = new MemoryStream(256 * 1024);
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }
        catch { return Array.Empty<byte>(); }
    }

    private void ShowUiOverlayForControlCenter()
    {
        // 1. Capture the exact live game frame so the Control Center floats OVER the game (PS5 style)
        string? liveBg = CaptureLiveGameBackdropDataUrl();

        // 2. Bringing WebView2 to front shifts focus away from the game, so PauseOnFocusLoss = true
        // natively and cleanly pauses PCSX2 at the exact frame (zero double-toggle glitches!).
        _showingGameView = false;
        SetEscHotkey(false);
        _webView.BringToFront();
        Activate();
        _webView.Focus();

        if (!string.IsNullOrEmpty(liveBg))
        {
            string jsonUrl = System.Text.Json.JsonSerializer.Serialize(liveBg);
            _webView.CoreWebView2?.ExecuteScriptAsync($"window.__pcs5SetLiveGameBg && window.__pcs5SetLiveGameBg({jsonUrl});");
        }
        _webView.CoreWebView2?.PostWebMessageAsString("open-ingame-cc");
    }

    private void ReturnToEmbeddedGame()
    {
        if (!_pcsx2.IsRunning) return;
        _webView.CoreWebView2?.ExecuteScriptAsync("window.__pcs5SetLiveGameBg && window.__pcs5SetLiveGameBg(null);");
        if (_embeddedGameHwnd != IntPtr.Zero)
        {
            _showingGameView = true;
            SetEscHotkey(true);
            _gameHostPanel.Visible = true;
            _gameHostPanel.BringToFront();
            ResizeEmbeddedGame();
            SetFocus(_embeddedGameHwnd);
        }
        else
        {
            _pcsx2.FocusGameWindow();
        }
    }

    private void OnExternalGameStopped()
    {
        if (IsDisposed) return;
        try
        {
            BeginInvoke(() =>
            {
                TopMost = false;
                _embeddedGameHwnd = IntPtr.Zero;
                _showingGameView = false;
                SetEscHotkey(false);
                _gameHostPanel.Visible = false;
                _webView.BringToFront();
                Activate();
                _webView.Focus();
                _webView.CoreWebView2?.PostWebMessageAsString("game-exited");
            });
        }
        catch { }
    }

    private void ToggleFullscreen() => ApplyFullscreen(!_isFullscreen);

    private void ApplyFullscreen(bool fullscreen)
    {
        _isFullscreen = fullscreen;
        if (_isFullscreen)
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            Size = new Size(1280, 720);
            CenterToScreen();
        }
        ResizeEmbeddedGame();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F11)
        {
            e.Handled = true;
            ToggleFullscreen();
        }
    }

    private void OnWindowClosed(object? sender, FormClosedEventArgs e)
    {
        _padMenuTimer.Stop();
        _padMenuTimer.Dispose();
        SetEscHotkey(false);
        UnregisterHotKey(Handle, HOTKEY_F9);
        UnregisterHotKey(Handle, HOTKEY_SHIFT_TAB);
        UnregisterHotKey(Handle, HOTKEY_F11);
        UnregisterHotKey(Handle, HOTKEY_F8);
        _server.Dispose();
        _pcsx2.Dispose();
        _native.Dispose();
        _lrps2.Dispose();
    }
}


