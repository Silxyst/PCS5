// language: C#, file: installer-app/Program.cs, target: Modern PS5-Styled Single-File Windows Installer (PCS5-Setup.exe)
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace PCS5.Setup;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--verify", StringComparison.OrdinalIgnoreCase)))
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pcs5-payload.zip");
            Console.WriteLine(s != null ? $"PAYLOAD_OK: {s.Length} bytes" : "PAYLOAD_MISSING");
            return s != null ? 0 : 1;
        }

        bool autoUpdate = args.Any(a => a.Equals("--auto-update", StringComparison.OrdinalIgnoreCase));
        string? customDir = GetArg(args, "--dir");
        string? targetVersion = GetArg(args, "--version");
        int waitPid = 0;
        if (int.TryParse(GetArg(args, "--wait-pid"), out int parsedPid) && parsedPid > 0)
            waitPid = parsedPid;

        ApplicationConfiguration.Initialize();
        Application.Run(new Ps5SetupForm(autoUpdate, customDir, waitPid, targetVersion));
        return 0;
    }

    private static string? GetArg(string[] args, string key)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(key, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}

internal sealed class Ps5SetupForm : Form
{
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HT_CAPTION = 0x2;

    private enum SetupPage { Welcome, Options, Installing, Done, Error }
    private SetupPage _page = SetupPage.Welcome;

    private readonly System.Windows.Forms.Timer _animTimer = new() { Interval = 16 };
    private readonly Particle[] _particles = new Particle[46];
    private float _time;
    private Image? _hdIcon;

    // Install options
    private string _installDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PCS5");
    private bool _createDesktopShortcut = true;
    private bool _createStartMenuShortcut = true;
    private bool _launchAfterInstall = true;
    private readonly bool _autoUpdateMode;
    private readonly int _waitPid;
    private readonly string _targetVersion;

    // Progress state
    private float _progress;
    private float _displayProgress;
    private string _statusTitle = "Preparando instalação...";
    private string _statusDetail = "";
    private string _errorMessage = "";
    private bool _installing;

    // Interactive hitboxes (recomputed on paint)
    private Rectangle _btnClose, _btnMin;
    private Rectangle _btnPrimary, _btnSecondary, _btnBrowse;
    private Rectangle _chkDesktop, _chkStart, _chkLaunch;
    private Point _mousePos;

    private struct Particle
    {
        public float X, Y, Vx, Vy, R, Alpha, Phase;
        public bool Gold;
    }

    public Ps5SetupForm(bool autoUpdateMode = false, string? customDir = null, int waitPid = 0, string? targetVersion = null)
    {
        _autoUpdateMode = autoUpdateMode;
        _waitPid = waitPid;
        _targetVersion = string.IsNullOrWhiteSpace(targetVersion) ? "2.0.0" : targetVersion.Trim().TrimStart('v', 'V');
        if (!string.IsNullOrWhiteSpace(customDir))
            _installDir = Path.GetFullPath(customDir.Trim().Trim('"'));

        Text = _autoUpdateMode ? $"Atualizando Software do Sistema PCS5 v{_targetVersion}" : "Instalador do PCS5";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(920, 560);
        BackColor = Color.FromArgb(6, 10, 22);
        TopMost = _autoUpdateMode;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

        try
        {
            var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (exeIcon != null) Icon = exeIcon;
        }
        catch { }

        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pcs5-icon-hd.png");
            if (s != null) _hdIcon = Image.FromStream(s);
        }
        catch { }

        var rng = new Random(552026);
        for (int i = 0; i < _particles.Length; i++)
        {
            _particles[i] = new Particle
            {
                X = (float)rng.NextDouble() * 380f,
                Y = (float)rng.NextDouble() * 560f,
                Vx = (float)(rng.NextDouble() - 0.5) * 0.35f,
                Vy = -0.2f - (float)rng.NextDouble() * 0.55f,
                R = 1.2f + (float)rng.NextDouble() * 3.2f,
                Alpha = 0.16f + (float)rng.NextDouble() * 0.55f,
                Phase = (float)(rng.NextDouble() * Math.PI * 2),
                Gold = i % 3 == 0,
            };
        }

        _animTimer.Tick += (_, _) =>
        {
            _time += 0.016f;
            _displayProgress += (_progress - _displayProgress) * 0.16f;
            for (int i = 0; i < _particles.Length; i++)
            {
                ref var p = ref _particles[i];
                p.X += p.Vx + MathF.Sin(_time * 0.9f + p.Phase) * 0.16f;
                p.Y += p.Vy;
                if (p.Y < -10) { p.Y = Height + 10; p.X = (p.X + 137) % 380f; }
                if (p.X < -10) p.X = 380f;
                if (p.X > 390) p.X = -10f;
            }
            Invalidate();
        };
        _animTimer.Start();

        MouseMove += (_, e) =>
        {
            _mousePos = e.Location;
            Cursor = IsOverAnyInteractive(e.Location) ? Cursors.Hand : Cursors.Default;
        };
        MouseDown += OnFormMouseDown;
        FormClosed += (_, _) =>
        {
            _animTimer.Stop();
            _animTimer.Dispose();
            _hdIcon?.Dispose();
        };

        if (_autoUpdateMode)
        {
            Shown += (_, _) => StartInstall();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Native Windows 11 rounded corners + shadow
        try
        {
            int pref = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(Handle, 33, ref pref, sizeof(int));
        }
        catch { }
    }

    private bool IsOverAnyInteractive(Point p) =>
        _btnClose.Contains(p) || _btnMin.Contains(p) ||
        (_btnPrimary.Width > 0 && _btnPrimary.Contains(p)) ||
        (_btnSecondary.Width > 0 && _btnSecondary.Contains(p)) ||
        (_btnBrowse.Width > 0 && _btnBrowse.Contains(p)) ||
        (_chkDesktop.Width > 0 && _chkDesktop.Contains(p)) ||
        (_chkStart.Width > 0 && _chkStart.Contains(p)) ||
        (_chkLaunch.Width > 0 && _chkLaunch.Contains(p));

    private void OnFormMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        Point p = e.Location;

        if (_btnClose.Contains(p))
        {
            if (!_installing) Close();
            return;
        }
        if (_btnMin.Contains(p))
        {
            WindowState = FormWindowState.Minimized;
            return;
        }

        if (_page == SetupPage.Welcome)
        {
            if (_btnPrimary.Contains(p)) { StartInstall(); return; }
            if (_btnSecondary.Contains(p)) { _page = SetupPage.Options; return; }
        }
        else if (_page == SetupPage.Options)
        {
            if (_btnBrowse.Contains(p))
            {
                using var fbd = new FolderBrowserDialog
                {
                    Description = "Escolha a pasta onde o PCS5 será instalado",
                    SelectedPath = Directory.Exists(_installDir) ? _installDir : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    UseDescriptionForTitle = true,
                };
                if (fbd.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                {
                    string chosen = fbd.SelectedPath;
                    if (!chosen.EndsWith("PCS5", StringComparison.OrdinalIgnoreCase))
                        chosen = Path.Combine(chosen, "PCS5");
                    _installDir = chosen;
                }
                return;
            }
            if (_chkDesktop.Contains(p)) { _createDesktopShortcut = !_createDesktopShortcut; return; }
            if (_chkStart.Contains(p)) { _createStartMenuShortcut = !_createStartMenuShortcut; return; }
            if (_chkLaunch.Contains(p)) { _launchAfterInstall = !_launchAfterInstall; return; }
            if (_btnPrimary.Contains(p)) { StartInstall(); return; }
            if (_btnSecondary.Contains(p)) { _page = SetupPage.Welcome; return; }
        }
        else if (_page == SetupPage.Done)
        {
            if (_btnPrimary.Contains(p)) { LaunchInstalledPcs5AndClose(); return; }
            if (_btnSecondary.Contains(p)) { Close(); return; }
        }
        else if (_page == SetupPage.Error)
        {
            if (_btnPrimary.Contains(p)) { _page = SetupPage.Options; return; }
            if (_btnSecondary.Contains(p)) { Close(); return; }
        }

        // Drag window anywhere outside buttons
        if (e.Y < 80 || e.X < 360)
        {
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
        }
    }

    private void StartInstall()
    {
        if (_installing) return;
        _installing = true;
        _page = SetupPage.Installing;
        _progress = 0.02f;
        _displayProgress = 0.02f;
        _statusTitle = _autoUpdateMode
            ? $"Preparando atualização para PCS5 v{_targetVersion}..."
            : "Preparando pasta de instalação...";
        _statusDetail = _installDir;

        _ = Task.Run(() =>
        {
            try
            {
                RunInstallationPipeline();
                BeginInvoke(() =>
                {
                    _installing = false;
                    _progress = 1f;
                    _page = SetupPage.Done;
                    if (_launchAfterInstall || _autoUpdateMode)
                    {
                        int delayMs = _autoUpdateMode ? 900 : 1200;
                        _ = Task.Delay(delayMs).ContinueWith(_ =>
                        {
                            try { if (!IsDisposed) BeginInvoke(LaunchInstalledPcs5AndClose); } catch { }
                        });
                    }
                });
            }
            catch (Exception ex)
            {
                BeginInvoke(() =>
                {
                    _installing = false;
                    _errorMessage = ex.Message;
                    _page = SetupPage.Error;
                });
            }
        });
    }

    private void RunInstallationPipeline()
    {
        // Wait gracefully for the calling PCS5 process to flush saves/CloudSync and exit cleanly
        if (_waitPid > 0)
        {
            _statusTitle = "Aguardando o PCS5 salvar dados e fechar...";
            _statusDetail = $"Processo #{_waitPid}";
            try
            {
                using var parent = Process.GetProcessById(_waitPid);
                parent.WaitForExit(6000);
            }
            catch { }
        }

        // Close any remaining PCS5 / pcsx2-qt instance cleanly so upgrades never hit file-lock errors
        try
        {
            int myPid = Environment.ProcessId;
            foreach (var name in new[] { "PCS5", "pcsx2-qt" })
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    if (p.Id == myPid) continue;
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(1500)) p.Kill();
                        }
                    }
                    catch { }
                }
            }
            Thread.Sleep(450);
        }
        catch { }

        Directory.CreateDirectory(_installDir);
        string[] dirs =
        {
            "Games", "data", @"data\bios", @"data\covers", @"data\snaps",
            @"data\sstates", @"data\videos", @"data\media", @"data\logs",
            @"data\libretro\system\pcsx2\memcards",
        };
        foreach (string d in dirs) Directory.CreateDirectory(Path.Combine(_installDir, d));

        using var payloadStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("pcs5-payload.zip")
            ?? throw new InvalidOperationException("Pacote interno pcs5-payload.zip não encontrado no instalador.");

        using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
        var entries = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
        int total = Math.Max(1, entries.Count);
        string fullRoot = Path.GetFullPath(_installDir);

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            string destPath = Path.GetFullPath(Path.Combine(fullRoot, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!destPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) continue;

            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            ExtractEntryWithRetry(entry, destPath);

            if (i % 4 == 0 || i == entries.Count - 1)
            {
                float pct = 0.06f + 0.84f * ((i + 1) / (float)total);
                string phase = entry.FullName.StartsWith("runtime/", StringComparison.OrdinalIgnoreCase)
                    ? (_autoUpdateMode ? "Atualizando Motor Gráfico Vulkan / DX12..." : "Instalando Motor Gráfico Vulkan / DX12...")
                    : entry.FullName.StartsWith("web-ps5-ui/", StringComparison.OrdinalIgnoreCase)
                        ? (_autoUpdateMode ? "Atualizando Interface Console PS5..." : "Instalando Interface Console PS5...")
                        : (_autoUpdateMode ? "Atualizando Núcleo PCS5 & Runtime..." : "Instalando Núcleo PCS5 & Runtime...");
                _progress = pct;
                _statusTitle = phase;
                _statusDetail = entry.Name;
            }
        }

        _progress = 0.93f;
        _statusTitle = _autoUpdateMode ? "Finalizando atualização do sistema..." : "Criando atalhos e desinstalador do Windows...";
        _statusDetail = _autoUpdateMode ? "Jogos e saves preservados 100%" : "Registrando PCS5 no sistema";

        string exePath = Path.Combine(_installDir, "PCS5.exe");
        string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PCS5.lnk");
        string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");
        string startMenuLnk = Path.Combine(startMenuDir, "PCS5.lnk");

        if (_createDesktopShortcut && (!_autoUpdateMode || File.Exists(desktopLnk)))
        {
            CreateWindowsShortcut(desktopLnk, exePath, _installDir, "PCS5 — Emulador de PlayStation 2");
        }
        if (_createStartMenuShortcut && (!_autoUpdateMode || File.Exists(startMenuLnk)))
        {
            Directory.CreateDirectory(startMenuDir);
            CreateWindowsShortcut(startMenuLnk, exePath, _installDir, "PCS5 — Emulador de PlayStation 2");
        }

        WriteUninstallerAndRegistry(_installDir, exePath, _targetVersion);
        _progress = 1.0f;
        _statusTitle = _autoUpdateMode ? $"Atualização PCS5 v{_targetVersion} concluída!" : "Instalação concluída!";
        _statusDetail = _autoUpdateMode ? "Reiniciando o console PCS5..." : exePath;
        Thread.Sleep(260);
    }

    private static void ExtractEntryWithRetry(ZipArchiveEntry entry, string destPath)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                entry.ExtractToFile(destPath, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(250 * (attempt + 1));
            }
            catch (UnauthorizedAccessException) when (attempt < 5)
            {
                Thread.Sleep(250 * (attempt + 1));
            }
        }
    }

    private static void CreateWindowsShortcut(string lnkPath, string targetExe, string workDir, string description)
    {
        try
        {
            Type? t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return;
            dynamic shell = Activator.CreateInstance(t)!;
            dynamic sc = shell.CreateShortcut(lnkPath);
            sc.TargetPath = targetExe;
            sc.WorkingDirectory = workDir;
            sc.IconLocation = targetExe + ",0";
            sc.Description = description;
            sc.Save();
        }
        catch { }
    }

    private static void WriteUninstallerAndRegistry(string installDir, string exePath, string version)
    {
        try
        {
            string uninstPs1 = Path.Combine(installDir, "Uninstall-PCS5.ps1");
            string script = $@"
Add-Type -AssemblyName System.Windows.Forms
$res = [System.Windows.Forms.MessageBox]::Show('Deseja desinstalar o PCS5? Seus jogos (Games) e saves (data) serao preservados.', 'Desinstalar PCS5', 'YesNo', 'Question')
if ($res -ne 'Yes') {{ exit 0 }}
Get-Process -Name 'PCS5','pcsx2-qt' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
Remove-Item -Path ([Environment]::GetFolderPath('Desktop') + '\PCS5.lnk') -Force -ErrorAction SilentlyContinue
Remove-Item -Path ([Environment]::GetFolderPath('StartMenu') + '\Programs\PCS5.lnk') -Force -ErrorAction SilentlyContinue
Remove-Item -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PCS5' -Recurse -Force -ErrorAction SilentlyContinue
Get-ChildItem -Path '{installDir}' | Where-Object {{ $_.Name -notin @('Games','data') }} | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
[System.Windows.Forms.MessageBox]::Show('PCS5 desinstalado com sucesso. Seus jogos e saves foram mantidos.', 'PCS5', 'OK', 'Information')
";
            File.WriteAllText(uninstPs1, script.Trim(), new UTF8Encoding(false));

            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PCS5");
            key?.SetValue("DisplayName", "PCS5 — Emulador de PlayStation 2");
            key?.SetValue("DisplayVersion", version);
            key?.SetValue("Publisher", "PCS5 Project");
            key?.SetValue("DisplayIcon", exePath);
            key?.SetValue("InstallLocation", installDir);
            key?.SetValue("UninstallString", $"powershell.exe -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{uninstPs1}\"");
            key?.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key?.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        catch { }
    }

    private void LaunchInstalledPcs5AndClose()
    {
        try
        {
            string exe = Path.Combine(_installDir, "PCS5.exe");
            if (File.Exists(exe))
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = _installDir,
                    UseShellExecute = true,
                };
                if (_autoUpdateMode)
                    psi.Arguments = $"--just-updated \"{_targetVersion}\"";
                Process.Start(psi);
            }
        }
        catch { }
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // Reset dynamic hitboxes
        _btnPrimary = _btnSecondary = _btnBrowse = _chkDesktop = _chkStart = _chkLaunch = Rectangle.Empty;

        // 1. Full window deep obsidian-sapphire background
        using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(7, 12, 26), Color.FromArgb(4, 7, 16), 35f))
            g.FillRectangle(bg, ClientRectangle);

        // 2. Left Hero Panel (360px) — PS5 Sapphire/Gold Atmosphere + 60 FPS Bokeh Particles
        var leftRect = new Rectangle(0, 0, 360, Height);
        using (var leftGrad = new LinearGradientBrush(leftRect, Color.FromArgb(10, 34, 82), Color.FromArgb(5, 11, 28), 65f))
            g.FillRectangle(leftGrad, leftRect);

        // Volumetric soft radial glow behind the 3D icon
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(40, 60, 280, 280);
            using var pgb = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(75, 56, 189, 248),
                SurroundColors = new[] { Color.FromArgb(0, 0, 112, 209) },
            };
            g.FillEllipse(pgb, 40, 60, 280, 280);
        }

        // Animated sapphire & gold bokeh dust
        g.SetClip(leftRect);
        for (int i = 0; i < _particles.Length; i++)
        {
            var pt = _particles[i];
            float tw = 0.55f + 0.45f * MathF.Sin(_time * 2.2f + pt.Phase);
            int a = Math.Clamp((int)(pt.Alpha * tw * 255), 0, 255);
            Color c = pt.Gold ? Color.FromArgb(a, 245, 196, 81) : Color.FromArgb(a, 125, 211, 252);
            using var br = new SolidBrush(c);
            g.FillEllipse(br, pt.X - pt.R, pt.Y - pt.R, pt.R * 2, pt.R * 2);
        }
        g.ResetClip();

        // Subtle separator line between left hero and right wizard panel
        using (var sep = new Pen(Color.FromArgb(36, 255, 255, 255), 1f))
            g.DrawLine(sep, 360, 0, 360, Height);

        // 3D HD PCS5 Icon + Wordmark on Left Panel
        if (_hdIcon != null)
        {
            g.DrawImage(_hdIcon, new Rectangle(116, 92, 128, 128));
        }
        DrawCenteredText(g, "PCS5", new Font("Segoe UI Light", 30f, FontStyle.Regular), Color.White, new Rectangle(0, 232, 360, 48));
        DrawCenteredText(g, "PLAYSTATION 2 • CONSOLE OS", new Font("Segoe UI", 8.5f, FontStyle.Bold), Color.FromArgb(150, 186, 224, 255), new Rectangle(0, 278, 360, 22));

        // Feature pills on Left Panel
        string[] feats = { "✦  Motor Vulkan 1.3 • 1080p / 4K", "✦  Interface PlayStation 5 Completa", "✦  RetroAchievements & Netplay Co-op", "✦  Pronto para DualSense & Xbox" };
        int fy = 338;
        using var featFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        foreach (string f in feats)
        {
            var pill = new Rectangle(34, fy, 292, 34);
            FillRoundedRect(g, pill, 10, Color.FromArgb(20, 255, 255, 255));
            DrawRoundedRect(g, pill, 10, Color.FromArgb(26, 255, 255, 255), 1f);
            using var fb = new SolidBrush(Color.FromArgb(225, 238, 255));
            g.DrawString(f, featFont, fb, new RectangleF(48, fy + 8, 270, 22));
            fy += 42;
        }

        // 3. Top Window Controls (Minimize / Close)
        _btnMin = new Rectangle(Width - 88, 16, 32, 32);
        _btnClose = new Rectangle(Width - 48, 16, 32, 32);
        DrawWindowBtn(g, _btnMin, "—", false);
        DrawWindowBtn(g, _btnClose, "✕", true);

        // Step indicator pills at top of Right Panel
        DrawStepHeader(g, 396, 24);

        // 4. Right Panel Content by Page
        var content = new Rectangle(396, 78, Width - 432, Height - 110);
        switch (_page)
        {
            case SetupPage.Welcome: DrawWelcomePage(g, content); break;
            case SetupPage.Options: DrawOptionsPage(g, content); break;
            case SetupPage.Installing: DrawInstallingPage(g, content); break;
            case SetupPage.Done: DrawDonePage(g, content); break;
            case SetupPage.Error: DrawErrorPage(g, content); break;
        }

        // Outer glass border
        using var outerPen = new Pen(Color.FromArgb(42, 125, 211, 252), 1f);
        g.DrawRectangle(outerPen, 0, 0, Width - 1, Height - 1);
    }

    private void DrawStepHeader(Graphics g, int x, int y)
    {
        string[] steps = { "1. Início", "2. Opções", "3. Instalação", "4. Pronto" };
        int activeIdx = _page switch
        {
            SetupPage.Welcome => 0,
            SetupPage.Options => 1,
            SetupPage.Installing => 2,
            _ => 3,
        };
        using var f = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        int cx = x;
        for (int i = 0; i < steps.Length; i++)
        {
            bool active = i == activeIdx;
            bool done = i < activeIdx;
            Color col = active ? Color.FromArgb(88, 196, 255) : done ? Color.FromArgb(148, 220, 180) : Color.FromArgb(95, 130, 165);
            using var br = new SolidBrush(col);
            g.DrawString(steps[i], f, br, cx, y + 6);
            cx += 96;
        }
    }

    private void DrawWelcomePage(Graphics g, Rectangle r)
    {
        using var h1 = new Font("Segoe UI Semibold", 22f);
        using var sub = new Font("Segoe UI", 10.5f);
        using var lbl = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var muted = new Font("Segoe UI", 9.5f);

        g.DrawString("Bem-vindo ao Instalador PCS5", h1, Brushes.White, r.X, r.Y + 12);
        using (var sb = new SolidBrush(Color.FromArgb(182, 200, 224)))
            g.DrawString("Instale o emulador de PlayStation 2 com interface de nova geração PS5, motor Vulkan 1.3 e tudo pronto para jogar em 1080p/4K.", sub, sb, new RectangleF(r.X, r.Y + 62, r.Width, 54));

        // Info card
        var card = new Rectangle(r.X, r.Y + 132, r.Width, 176);
        FillRoundedRect(g, card, 16, Color.FromArgb(18, 255, 255, 255));
        DrawRoundedRect(g, card, 16, Color.FromArgb(30, 255, 255, 255), 1f);

        g.DrawString("O que será instalado:", lbl, Brushes.White, card.X + 20, card.Y + 18);
        using (var mb = new SolidBrush(Color.FromArgb(185, 205, 232)))
        {
            g.DrawString("•  PCS5 Console OS + Runtime .NET 10 embutido (zero dependências)", muted, mb, card.X + 20, card.Y + 48);
            g.DrawString("•  Motor Gráfico Vulkan 1.3 / DirectX 12 pré-otimizado", muted, mb, card.X + 20, card.Y + 74);
            g.DrawString("•  Pastas prontas para Jogos (Games/) e BIOS (data/bios/)", muted, mb, card.X + 20, card.Y + 100);
            g.DrawString($"•  Destino padrão:  {_installDir}", muted, mb, card.X + 20, card.Y + 130);
        }

        _btnSecondary = new Rectangle(r.X, r.Bottom - 54, 186, 46);
        _btnPrimary = new Rectangle(r.Right - 220, r.Bottom - 54, 220, 46);
        DrawButton(g, _btnSecondary, "⚙  Personalizar", false);
        DrawButton(g, _btnPrimary, "Instalar Agora  →", true);
    }

    private void DrawOptionsPage(Graphics g, Rectangle r)
    {
        using var h1 = new Font("Segoe UI Semibold", 20f);
        using var lbl = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var body = new Font("Segoe UI", 9.5f);

        g.DrawString("Opções de Instalação", h1, Brushes.White, r.X, r.Y + 6);

        // Folder box
        g.DrawString("Pasta de destino", lbl, Brushes.White, r.X, r.Y + 62);
        var pathBox = new Rectangle(r.X, r.Y + 86, r.Width - 126, 42);
        FillRoundedRect(g, pathBox, 10, Color.FromArgb(22, 255, 255, 255));
        DrawRoundedRect(g, pathBox, 10, Color.FromArgb(45, 125, 211, 252), 1f);
        using (var pb = new SolidBrush(Color.FromArgb(232, 242, 255)))
            g.DrawString(_installDir, body, pb, new RectangleF(pathBox.X + 12, pathBox.Y + 11, pathBox.Width - 20, 22));

        _btnBrowse = new Rectangle(r.Right - 116, r.Y + 86, 116, 42);
        DrawButton(g, _btnBrowse, "Procurar...", false);

        string freeInfo = GetDriveFreeSpaceText(_installDir);
        using (var fb = new SolidBrush(Color.FromArgb(140, 175, 210)))
            g.DrawString($"Espaço necessário: ~280 MB   •   {freeInfo}", new Font("Segoe UI", 8.5f), fb, r.X, r.Y + 136);

        // Styled toggles
        _chkDesktop = new Rectangle(r.X, r.Y + 178, r.Width, 44);
        _chkStart = new Rectangle(r.X, r.Y + 230, r.Width, 44);
        _chkLaunch = new Rectangle(r.X, r.Y + 282, r.Width, 44);
        DrawToggleRow(g, _chkDesktop, "Criar atalho na Área de Trabalho", _createDesktopShortcut);
        DrawToggleRow(g, _chkStart, "Criar atalho no Menu Iniciar", _createStartMenuShortcut);
        DrawToggleRow(g, _chkLaunch, "Abrir o PCS5 automaticamente ao concluir", _launchAfterInstall);

        _btnSecondary = new Rectangle(r.X, r.Bottom - 54, 140, 46);
        _btnPrimary = new Rectangle(r.Right - 220, r.Bottom - 54, 220, 46);
        DrawButton(g, _btnSecondary, "←  Voltar", false);
        DrawButton(g, _btnPrimary, "Iniciar Instalação", true);
    }

    private void DrawInstallingPage(Graphics g, Rectangle r)
    {
        using var h1 = new Font("Segoe UI Semibold", 20f);
        using var sub = new Font("Segoe UI", 10.5f);
        using var detail = new Font("Segoe UI", 9f);

        g.DrawString(_autoUpdateMode ? $"Atualizando PCS5 para v{_targetVersion}..." : "Instalando o PCS5...", h1, Brushes.White, r.X, r.Y + 34);
        using (var sb = new SolidBrush(Color.FromArgb(175, 212, 255)))
            g.DrawString(_statusTitle, sub, sb, r.X, r.Y + 84);

        // Glowing PS5 progress bar
        int pctInt = Math.Clamp((int)Math.Round(_displayProgress * 100), 0, 100);
        using (var pctFont = new Font("Segoe UI Light", 34f))
            g.DrawString($"{pctInt}%", pctFont, Brushes.White, r.X, r.Y + 136);

        var barBg = new Rectangle(r.X, r.Y + 206, r.Width, 16);
        FillRoundedRect(g, barBg, 8, Color.FromArgb(28, 255, 255, 255));
        int fillW = Math.Max(16, (int)(barBg.Width * Math.Clamp(_displayProgress, 0.02f, 1f)));
        var barFill = new Rectangle(barBg.X, barBg.Y, fillW, barBg.Height);
        using (var grad = new LinearGradientBrush(barBg, Color.FromArgb(0, 112, 209), Color.FromArgb(245, 196, 81), 0f))
        using (var path = CreateRoundedPath(barFill, 8))
            g.FillPath(grad, path);

        using (var db = new SolidBrush(Color.FromArgb(135, 165, 200)))
            g.DrawString(_statusDetail, detail, db, new RectangleF(r.X, r.Y + 236, r.Width, 24));

        if (_autoUpdateMode)
        {
            var note = new Rectangle(r.X, r.Y + 286, r.Width, 64);
            FillRoundedRect(g, note, 12, Color.FromArgb(18, 52, 211, 153));
            DrawRoundedRect(g, note, 12, Color.FromArgb(46, 52, 211, 153), 1f);
            using var nb = new SolidBrush(Color.FromArgb(190, 240, 220));
            g.DrawString("🛡 Atualização Automática de Console — Não feche esta janela.\nSeus jogos (Games\\), Memory Cards e configurações serão preservados.", detail, nb, new RectangleF(note.X + 16, note.Y + 13, note.Width - 28, 42));
        }
    }

    private void DrawDonePage(Graphics g, Rectangle r)
    {
        using var h1 = new Font("Segoe UI Semibold", 22f);
        using var sub = new Font("Segoe UI", 10.5f);
        using var muted = new Font("Segoe UI", 9.5f);

        // Luminous green-cyan check badge
        var badge = new Rectangle(r.X, r.Y + 16, 56, 56);
        using (var br = new SolidBrush(Color.FromArgb(40, 34, 197, 94))) g.FillEllipse(br, badge);
        using (var pen = new Pen(Color.FromArgb(220, 52, 211, 153), 2.5f)) g.DrawEllipse(pen, badge);
        DrawCenteredText(g, "✓", new Font("Segoe UI", 24f, FontStyle.Bold), Color.FromArgb(74, 222, 128), badge);

        g.DrawString(_autoUpdateMode ? $"PCS5 v{_targetVersion} atualizado!" : "PCS5 instalado com sucesso!", h1, Brushes.White, r.X, r.Y + 90);
        using (var sb = new SolidBrush(Color.FromArgb(182, 202, 228)))
            g.DrawString(_autoUpdateMode
                ? "Atualização concluída com sucesso! O console PCS5 está reiniciando automaticamente com seus jogos e saves preservados."
                : "Tudo está pronto. Ao abrir o PCS5, basta selecionar sua BIOS de PS2 e apontar a pasta com seus jogos.", sub, sb, new RectangleF(r.X, r.Y + 138, r.Width, 54));

        var card = new Rectangle(r.X, r.Y + 204, r.Width, 86);
        FillRoundedRect(g, card, 14, Color.FromArgb(18, 255, 255, 255));
        DrawRoundedRect(g, card, 14, Color.FromArgb(30, 52, 211, 153), 1f);
        using (var mb = new SolidBrush(Color.FromArgb(200, 222, 245)))
        {
            g.DrawString($"Local instalado:  {_installDir}", muted, mb, card.X + 18, card.Y + 18);
            g.DrawString("Pasta de Jogos pronta em:  Games\\", muted, mb, card.X + 18, card.Y + 46);
        }

        _btnSecondary = new Rectangle(r.X, r.Bottom - 54, 140, 46);
        _btnPrimary = new Rectangle(r.Right - 230, r.Bottom - 54, 230, 46);
        DrawButton(g, _btnSecondary, "Fechar", false);
        DrawButton(g, _btnPrimary, "▶  Abrir PCS5 Agora", true);
    }

    private void DrawErrorPage(Graphics g, Rectangle r)
    {
        using var h1 = new Font("Segoe UI Semibold", 20f);
        using var sub = new Font("Segoe UI", 10f);
        using (var errBr = new SolidBrush(Color.FromArgb(252, 165, 165)))
            g.DrawString("Falha na instalação", h1, errBr, r.X, r.Y + 24);
        using (var sb = new SolidBrush(Color.FromArgb(220, 200, 205)))
            g.DrawString(_errorMessage, sub, sb, new RectangleF(r.X, r.Y + 76, r.Width, 180));

        _btnSecondary = new Rectangle(r.X, r.Bottom - 54, 140, 46);
        _btnPrimary = new Rectangle(r.Right - 200, r.Bottom - 54, 200, 46);
        DrawButton(g, _btnSecondary, "Fechar", false);
        DrawButton(g, _btnPrimary, "Tentar Novamente", true);
    }

    private void DrawToggleRow(Graphics g, Rectangle r, string label, bool on)
    {
        bool hov = r.Contains(_mousePos);
        FillRoundedRect(g, r, 12, Color.FromArgb(hov ? 26 : 16, 255, 255, 255));
        DrawRoundedRect(g, r, 12, Color.FromArgb(on ? 75 : 24, 88, 196, 255), 1f);
        using var f = new Font("Segoe UI", 9.8f);
        g.DrawString(label, f, Brushes.White, r.X + 16, r.Y + 12);

        var sw = new Rectangle(r.Right - 58, r.Y + 11, 42, 22);
        FillRoundedRect(g, sw, 11, on ? Color.FromArgb(0, 132, 235) : Color.FromArgb(55, 65, 85));
        int knobX = on ? sw.Right - 19 : sw.X + 3;
        g.FillEllipse(Brushes.White, knobX, sw.Y + 3, 16, 16);
    }

    private void DrawButton(Graphics g, Rectangle r, string text, bool primary)
    {
        bool hov = r.Contains(_mousePos);
        if (primary)
        {
            Color c1 = hov ? Color.FromArgb(88, 196, 255) : Color.FromArgb(0, 122, 224);
            Color c2 = hov ? Color.FromArgb(220, 245, 255) : Color.FromArgb(56, 189, 248);
            using var grad = new LinearGradientBrush(r, c1, c2, 15f);
            using var p = CreateRoundedPath(r, r.Height / 2);
            g.FillPath(grad, p);
            DrawCenteredText(g, text, new Font("Segoe UI", 10.5f, FontStyle.Bold), hov ? Color.FromArgb(6, 12, 26) : Color.White, r);
        }
        else
        {
            FillRoundedRect(g, r, r.Height / 2, Color.FromArgb(hov ? 36 : 18, 255, 255, 255));
            DrawRoundedRect(g, r, r.Height / 2, Color.FromArgb(hov ? 120 : 45, 255, 255, 255), 1.2f);
            DrawCenteredText(g, text, new Font("Segoe UI", 10f, FontStyle.Regular), Color.White, r);
        }
    }

    private void DrawWindowBtn(Graphics g, Rectangle r, string sym, bool isClose)
    {
        bool hov = r.Contains(_mousePos);
        Color bg = hov ? (isClose ? Color.FromArgb(220, 239, 68, 68) : Color.FromArgb(40, 255, 255, 255)) : Color.FromArgb(14, 255, 255, 255);
        FillRoundedRect(g, r, 16, bg);
        DrawCenteredText(g, sym, new Font("Segoe UI", 10f, FontStyle.Bold), Color.White, r);
    }

    private static string GetDriveFreeSpaceText(string path)
    {
        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(root)) return "";
            var di = new DriveInfo(root);
            double gb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
            return $"Livre no disco {root.TrimEnd('\\')}: {gb:0.0} GB";
        }
        catch { return ""; }
    }

    private static GraphicsPath CreateRoundedPath(Rectangle r, int radius)
    {
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void FillRoundedRect(Graphics g, Rectangle r, int radius, Color color)
    {
        using var p = CreateRoundedPath(r, radius);
        using var b = new SolidBrush(color);
        g.FillPath(b, p);
    }

    private static void DrawRoundedRect(Graphics g, Rectangle r, int radius, Color color, float width)
    {
        using var p = CreateRoundedPath(r, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, p);
    }

    private static void DrawCenteredText(Graphics g, string text, Font font, Color color, Rectangle rect)
    {
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var br = new SolidBrush(color);
        g.DrawString(text, font, br, rect, sf);
        font.Dispose();
    }
}
