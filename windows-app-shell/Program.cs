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
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--port" && int.TryParse(args[i + 1], out int p)) port = p;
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
            using var srv = new PCS5Server(port, repoRoot, native, lrps2);
            srv.Start();
            Console.WriteLine($"[PCS5] Server-only em {srv.BaseUrl}");
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new PS5ConsoleWindow(repoRoot, port));
        return 0;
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

        string biosDir = GetArgValue(args, "--bios-dir") ?? @"C:\Users\fabya\Downloads\BIOS PS2";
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
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_F9 = 0x78;
    private const uint VK_TAB = 0x09;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly WebView2 _webView = new();
    private readonly PS2System _native = new();
    private readonly Lrps2Engine _lrps2;
    private readonly PCS5Server _server;
    private bool _isFullscreen = true;

    public PS5ConsoleWindow(string repoRoot, int port)
    {
        Text = "PCS5 — PlayStation 2 Emulator";
        BackColor = Color.FromArgb(4, 7, 16);
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        KeyPreview = true;
        ShowInTaskbar = true;

        var dllPath = Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll");
        var dataDir = Path.Combine(repoRoot, "data");
        _lrps2 = new Lrps2Engine(dllPath,
            systemDir: Path.Combine(dataDir, "libretro", "system"),
            saveDir: Path.Combine(dataDir, "libretro", "saves"));
        _server = new PCS5Server(port, repoRoot, _native, _lrps2);
        TryApplyIcon(repoRoot);

        _webView.Dock = DockStyle.Fill;
        _webView.DefaultBackgroundColor = Color.FromArgb(4, 7, 16);
        Controls.Add(_webView);

        Load += OnWindowLoad;
        KeyDown += OnWindowKeyDown;
        FormClosed += OnWindowClosed;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterHotKey(Handle, HOTKEY_F9, MOD_NOREPEAT, VK_F9);
        RegisterHotKey(Handle, HOTKEY_SHIFT_TAB, MOD_SHIFT | MOD_NOREPEAT, VK_TAB);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HOTKEY_F9 || id == HOTKEY_SHIFT_TAB)
            {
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
        };

        _webView.CoreWebView2.Navigate(_server.BaseUrl);
    }

    private void ToggleFullscreen()
    {
        _isFullscreen = !_isFullscreen;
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
        UnregisterHotKey(Handle, HOTKEY_F9);
        UnregisterHotKey(Handle, HOTKEY_SHIFT_TAB);
        _server.Dispose();
        _native.Dispose();
        _lrps2.Dispose();
    }
}


