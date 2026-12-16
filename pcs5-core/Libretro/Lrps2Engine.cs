// LRPS2/pcsx2_libretro is GPLv3 (PCSX2-derived libretro core). This file is an
// in-process libretro ABI host for PCS5 and does not copy PCSX2 source code;
// it only loads/calls the native core through the public libretro C ABI.
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PCS5.Core.Libretro;

/// <summary>
/// In-process libretro host for pcsx2_libretro.dll (LRPS2).
/// Implements IEmulatorEngine so PCS5Server can drive it through the existing API.
///
/// Threading: ALL retro_* calls are dispatched onto the dedicated emulator thread.
/// The public IEmulatorEngine methods are thread-safe for callers (server/UI thread).
/// </summary>
public sealed class Lrps2Engine : IEmulatorEngine, IDisposable
{
    private readonly string _dllPath;
    private readonly string _systemDir;
    private readonly string _saveDir;
    private string _saveStatesDir;
    private int _upscale = 1;
    private bool _frameLimiter = true;
    private double _speedMultiplier = 1.0;

    // BIOS source: real BIOS files are copied from here into systemDir/pcsx2/bios before load.
    public string? BiosSourceDirectory { get; set; }

    private LibretroCore? _core;
    private Thread? _thread;
    private volatile bool _running;
    private volatile bool _paused;
    private volatile bool _stopRequested;
    private volatile bool _resetRequested;
    private bool _gameLoaded;

    private readonly object _frameLock = new();
    private byte[] _frameRgba = Array.Empty<byte>();
    private int _width = 640;
    private int _height = 480;
    private double _fps;
    private double _targetFps = 60.0;
    private long _frameCount;
    private DateTimeOffset _startedAt;

    private string _title = "";
    private string _serial = "";
    private string _path = "";
    private string _mode = "lrps2";

    // Input state (written by server thread, read by emu thread via callback).
    private volatile int _padMask;
    private volatile int _padLx = 128;
    private volatile int _padLy = 128;
    private volatile int _padRx = 128;
    private volatile int _padRy = 128;

    // Keep delegates alive (GC must not collect them while native core holds pointers).
    private retro_environment_t? _envCb;
    private retro_video_refresh_t? _videoCb;
    private retro_audio_sample_t? _audioSampleCb;
    private retro_audio_sample_batch_t? _audioBatchCb;
    private retro_input_poll_t? _inputPollCb;
    private retro_input_state_t? _inputStateCb;
    private retro_log_printf_t? _logCb;

    // Core log capture (diagnostics for boot failures / BIOS issues).
    private readonly object _logLock = new();
    private readonly List<string> _coreLogLines = new(capacity: 512);
    private string _coreLogFilePath = "";

    // Pinned system/save directory strings for GET_SYSTEM_DIRECTORY / GET_SAVE_DIRECTORY.
    private GCHandle _systemDirHandle;
    private GCHandle _saveDirHandle;
    private IntPtr _systemDirPtr;
    private IntPtr _saveDirPtr;

    // Boot result handoff (per-boot attempt; do not reuse across boots).

    // Emu-thread action marshalling.
    private readonly object _actionLock = new();
    private readonly Queue<Action> _actions = new();

    public Lrps2Engine(string dllPath, string systemDir, string saveDir, string? biosSourceDirectory = null)
    {
        _dllPath = Path.GetFullPath(dllPath);
        _systemDir = Path.GetFullPath(systemDir);
        _saveDir = Path.GetFullPath(saveDir);
        _saveStatesDir = Path.Combine(_saveDir, "states");
        BiosSourceDirectory = biosSourceDirectory;
        Directory.CreateDirectory(_systemDir);
        Directory.CreateDirectory(_saveDir);
        Directory.CreateDirectory(_saveStatesDir);
    }

    public bool IsAvailable => File.Exists(_dllPath);
    public string SystemDir => _systemDir;
    public string SaveDir => _saveDir;
    public string DllPath => _dllPath;

    public bool IsRunning => _running;
    public bool IsPaused => _paused;
    public string ActiveTitle => _title;
    public string ActiveSerial => _serial;
    public string ActivePath => _path;

    public void Configure(string saveStatesDir, int upscale, bool frameLimiter, double speedMultiplier = 1.0)
    {
        if (!string.IsNullOrWhiteSpace(saveStatesDir))
        {
            _saveStatesDir = Path.GetFullPath(saveStatesDir);
            Directory.CreateDirectory(_saveStatesDir);
        }
        _upscale = Math.Clamp(upscale, 1, 4);
        _frameLimiter = frameLimiter;
        _speedMultiplier = Math.Clamp(speedMultiplier, 0.1, 10.0);
    }

    public (bool ok, string error) BootBuiltinDemo()
        => (false, "Demo nativa: use o motor nativo.");

    public (bool ok, string error) BootElf(string path, string? title = null, string? serial = null)
        => BootGame(path, "elf", title ?? Path.GetFileNameWithoutExtension(path), serial ?? "PS2-ELF");

    public (bool ok, string error) BootIso(string path, string? forcedSerial = null, string? title = null)
    {
        string serial = forcedSerial ?? "";
        if (string.IsNullOrWhiteSpace(serial))
        {
            // Best-effort serial from filename; server usually passes a resolved serial.
            serial = Path.GetFileNameWithoutExtension(path);
        }
        return BootGame(path, "iso", title ?? Path.GetFileNameWithoutExtension(path), serial);
    }

    public (bool ok, string error) BootBios(string path)
        => BootGame(path, "bios", $"BIOS PS2 ({Path.GetFileName(path)})", "BIOS");

    private (bool ok, string error) BootGame(string path, string mode, string title, string serial)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return (false, $"Arquivo não encontrado: {path}");
        if (!IsAvailable)
            return (false, $"pcsx2_libretro.dll não encontrada em '{_dllPath}'. Execute scripts/fetch-lrps2.ps1.");

        try
        {
            Stop();
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }

        if (_thread != null && _thread.IsAlive)
            return (false, "Sessão LRPS2 anterior ainda está ativa; não é seguro iniciar outra.");

        try
        {
            EnsureBiosPresent();
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }

        _title = title;
        _serial = string.IsNullOrWhiteSpace(serial) ? "PS2-GAME" : serial;
        _path = path;
        _mode = mode;
        _frameCount = 0;
        _fps = 0;
        _stopRequested = false;
        _resetRequested = false;
        _paused = false;

        var bootSignal = new ManualResetEventSlim(false);
        var bootResult = new BootResult();

        var thread = new Thread(() => EmuThreadMain(path, bootSignal, bootResult))
        {
            IsBackground = true,
            Name = "PCS5-LRPS2",
        };
        _thread = thread;
        _running = true;
        thread.Start();

        // Wait for init+load to complete (or fail). BIOS loading can take a moment.
        bool signaled = bootSignal.Wait(TimeSpan.FromSeconds(30));
        if (!signaled)
        {
            _stopRequested = true;
            _running = false;
            try { bootSignal.Dispose(); } catch { }
            string diag = BuildBootDiagnostics();
            return (false, $"Timeout ao inicializar LRPS2 (boot não respondeu em 30s).{diag}");
        }

        bootSignal.Dispose();
        return bootResult.Get();
    }
    private sealed class BootResult
    {
        private readonly object _lock = new();
        private (bool ok, string error) _value = (false, "Boot não iniciou.");
        public void Set((bool ok, string error) value) { lock (_lock) _value = value; }
        public (bool ok, string error) Get() { lock (_lock) return _value; }
    }

    private void EmuThreadMain(string gamePath, ManualResetEventSlim bootSignal, BootResult bootResult)
    {
        ResetCoreLogCapture($"{_mode}:{_path}");
        try
        {
            EnsureCoreInitializedOnEmuThread();
            LoadGameOnEmuThread(gamePath);
            bootResult.Set((true, ""));
        }
        catch (Exception ex)
        {
            string diag = BuildBootDiagnostics();
            bootResult.Set((false, $"LRPS2 não conseguiu carregar o jogo (verifique BIOS em system/pcsx2/bios). {ex.Message}{diag}"));
            _running = false;
            SafeUnloadAndDeinitOnEmuThread();
            TrySignalBoot(bootSignal);
            return;
        }

        TrySignalBoot(bootSignal);
        RunLoop();
        SafeUnloadAndDeinitOnEmuThread();
    }
    private static void TrySignalBoot(ManualResetEventSlim bootSignal)
    {
        try { bootSignal.Set(); }
        catch (ObjectDisposedException) { /* waiter timed out; boot result already reported */ }
    }

    private void EnsureCoreInitializedOnEmuThread()
    {
        if (_core != null) return;

        PinDirectoryStrings();

        _core = new LibretroCore(_dllPath);

        // Keep delegate instances alive for the lifetime of the core.
        _envCb = EnvironmentCallback;
        _videoCb = VideoRefreshCallback;
        _audioSampleCb = AudioSampleCallback;
        _audioBatchCb = AudioSampleBatchCallback;
        _inputPollCb = InputPollCallback;
        _inputStateCb = InputStateCallback;
        _logCb ??= LogCallback;

        _core.retro_set_environment(_envCb);
        _core.retro_set_video_refresh(_videoCb);
        _core.retro_set_audio_sample(_audioSampleCb);
        _core.retro_set_audio_sample_batch(_audioBatchCb);
        _core.retro_set_input_poll(_inputPollCb);
        _core.retro_set_input_state(_inputStateCb);
        _core.retro_init();
    }

    private void LoadGameOnEmuThread(string gamePath)
    {
        if (_core == null) throw new InvalidOperationException("Core not initialized.");

        IntPtr pathPtr = AllocUtf8(gamePath);
        try
        {
            var gameInfo = new retro_game_info
            {
                path = pathPtr,
                data = IntPtr.Zero,
                size = 0,
                meta = IntPtr.Zero,
            };

            bool ok = _core.retro_load_game(ref gameInfo);
            if (!ok)
            {
                string biosDir = Path.Combine(_systemDir, "pcsx2", "bios");
                string biosFiles = DescribeBiosFiles(biosDir);
                string coreLogTail = "";
                lock (_logLock)
                {
                    var tail = _coreLogLines.TakeLast(15).ToArray();
                    if (tail.Length > 0) coreLogTail = " core_log_tail=" + string.Join(" || ", tail);
                }
                throw new InvalidOperationException(
                    $"retro_load_game retornou false. system_dir='{_systemDir}', bios_dir='{biosDir}', bios_files=[{biosFiles}], core_log='{_coreLogFilePath}'.{coreLogTail} " +
                    "Confirme que a BIOS PS2 valida (.bin) esta em system/pcsx2/bios e que o jogo e compativel.");
            }

            _gameLoaded = true;
            _core.retro_get_system_av_info(out var av);
            ApplyAvInfo(av);
        }
        finally
        {
            Marshal.FreeHGlobal(pathPtr);
        }
    }

    private void ApplyAvInfo(retro_system_av_info av)
    {
        int w = (int)av.geometry.base_width;
        int h = (int)av.geometry.base_height;
        if (w <= 0) w = 640;
        if (h <= 0) h = 480;
        lock (_frameLock)
        {
            _width = w;
            _height = h;
            if (_frameRgba.Length != w * h * 4)
                _frameRgba = new byte[w * h * 4];
        }
        _targetFps = av.timing.fps > 1 ? av.timing.fps : 60.0;
    }

    private void RunLoop()
    {
        _startedAt = DateTimeOffset.UtcNow;
        var fpsTimer = Stopwatch.StartNew();
        long fpsFrames = 0;
        var frameTimer = Stopwatch.StartNew();
        double frameBudgetMs = 1000.0 / Math.Max(1.0, _targetFps);

        while (_running && !_stopRequested)
        {
            DrainActionsOnEmuThread();

            if (_paused)
            {
                Thread.Sleep(16);
                continue;
            }

            if (_resetRequested)
            {
                _resetRequested = false;
                try { _core?.retro_reset(); }
                catch { /* keep running; reset failure is non-fatal */ }
            }

            frameTimer.Restart();
            try
            {
                _core?.retro_run();
            }
            catch
            {
                // A core fault should stop the session cleanly rather than killing the process.
                _running = false;
                break;
            }

            _frameCount++;
            fpsFrames++;

            if (fpsTimer.ElapsedMilliseconds >= 1000)
            {
                _fps = fpsFrames * 1000.0 / fpsTimer.ElapsedMilliseconds;
                fpsFrames = 0;
                fpsTimer.Restart();
                frameBudgetMs = 1000.0 / Math.Max(1.0, _targetFps * _speedMultiplier);
            }

            if (_frameLimiter)
            {
                double elapsed = frameTimer.Elapsed.TotalMilliseconds;
                int sleepMs = (int)(frameBudgetMs - elapsed);
                if (sleepMs > 0)
                    Thread.Sleep(sleepMs);
            }
        }

        _running = false;
    }
    public string CoreLogFilePath => _coreLogFilePath;
    public IReadOnlyList<string> CoreLogLines { get { lock (_logLock) return _coreLogLines.ToArray(); } }

    private void ResetCoreLogCapture(string reason)
    {
        lock (_logLock) _coreLogLines.Clear();
        try
        {
            Directory.CreateDirectory(_saveDir);
            _coreLogFilePath = Path.Combine(_saveDir, "lrps2-core.log");
            File.AppendAllText(_coreLogFilePath,
                $"[{DateTimeOffset.Now:O}] [HOST] === LRPS2 session start ({reason}) ==={Environment.NewLine}" +
                $"[{DateTimeOffset.Now:O}] [HOST] dll='{_dllPath}' exists={File.Exists(_dllPath)}{Environment.NewLine}" +
                $"[{DateTimeOffset.Now:O}] [HOST] system_dir='{_systemDir}' save_dir='{_saveDir}'{Environment.NewLine}" +
                $"[{DateTimeOffset.Now:O}] [HOST] bios_dir='{Path.Combine(_systemDir, "pcsx2", "bios")}' bios_files=[{DescribeBiosFiles(Path.Combine(_systemDir, "pcsx2", "bios"))}]{Environment.NewLine}");
        }
        catch
        {
            // Logging must not block boot.
        }
    }

    private static string DescribeBiosFiles(string biosDir)
    {
        try
        {
            if (!Directory.Exists(biosDir)) return "(pasta ausente)";
            var files = Directory.GetFiles(biosDir, "*.*")
                .Select(p => new FileInfo(p))
                .Select(fi => $"{fi.Name}:{fi.Length}b")
                .ToArray();
            return files.Length == 0 ? "(vazio)" : string.Join(", ", files);
        }
        catch (Exception ex)
        {
            return $"(erro ao listar: {ex.Message})";
        }
    }

    private string BuildBootDiagnostics()
    {
        try
        {
            string biosDir = Path.Combine(_systemDir, "pcsx2", "bios");
            string biosFiles = DescribeBiosFiles(biosDir);
            string coreName = _core?.LibraryName ?? "(core nao inicializado)";
            string coreVer = _core?.LibraryVersion ?? "?";
            var lines = new List<string>
            {
                "",
                $"[diag] core={coreName} {coreVer}",
                $"[diag] dll={_dllPath} exists={File.Exists(_dllPath)}",
                $"[diag] retro_get_system_directory={_systemDir}",
                $"[diag] probed_bios_dir={biosDir}",
                $"[diag] bios_files={biosFiles}",
                $"[diag] save_dir={_saveDir}",
                $"[diag] core_log={_coreLogFilePath}",
            };

            // Include tail of core log for quick diagnosis (most relevant lines).
            string[] tail;
            lock (_logLock) { tail = _coreLogLines.TakeLast(30).ToArray(); }
            if (tail.Length > 0)
            {
                lines.Add("[diag] core_log_tail:");
                foreach (var l in tail) lines.Add("  " + l);
            }
            return string.Join(Environment.NewLine, lines);
        }
        catch (Exception ex)
        {
            return $"{Environment.NewLine}[diag] (falha ao montar diagnostico: {ex.Message})";
        }
    }
    private void LogCallback(int level, IntPtr fmt, IntPtr arg3, IntPtr arg4, IntPtr arg5, IntPtr arg6)
    {
        try
        {
            string rawFmt = fmt == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(fmt) ?? "";
            string message = rawFmt;

            // Common libretro pattern: log(level, "%s", msg)
            if (rawFmt == "%s" && arg3 != IntPtr.Zero && IsProbablyPointer(arg3))
            {
                message = Marshal.PtrToStringUTF8(arg3) ?? rawFmt;
            }
            else if (LooksLikeSingleStringFormat(rawFmt) && arg3 != IntPtr.Zero && IsProbablyPointer(arg3))
            {
                string s = Marshal.PtrToStringUTF8(arg3) ?? "";
                message = string.IsNullOrEmpty(s) ? rawFmt : rawFmt.Replace("%s", s);
            }
            else if (LooksLikeSingleValueFormat(rawFmt))
            {
                // For %u/%d/%i/%x the value is passed directly in the register (not a pointer).
                message = $"{rawFmt} [arg3={arg3.ToInt64()}]";
            }
            // For other formats (multiple args / unknown), keep raw fmt only.
            // Never dereference unknown pointers: that can AV (and did).

            string levelName = level switch
            {
                LibretroNative.RETRO_LOG_DEBUG => "DEBUG",
                LibretroNative.RETRO_LOG_INFO => "INFO",
                LibretroNative.RETRO_LOG_WARN => "WARN",
                LibretroNative.RETRO_LOG_ERROR => "ERROR",
                _ => $"L{level}"
            };

            string line = $"[{DateTimeOffset.Now:O}] [{levelName}] {message}".TrimEnd();
            lock (_logLock)
            {
                _coreLogLines.Add(line);
                if (_coreLogLines.Count > 2000)
                    _coreLogLines.RemoveRange(0, _coreLogLines.Count - 2000);
            }

            try
            {
                if (!string.IsNullOrEmpty(_coreLogFilePath))
                    File.AppendAllText(_coreLogFilePath, line + Environment.NewLine);
            }
            catch { /* log capture must never break emulation */ }

            Console.Error.WriteLine($"[LRPS2-CORE] {line}");
        }
        catch
        {
            // Never throw across native callback boundary.
        }
    }

    private static bool IsProbablyPointer(IntPtr p)
    {
        long v = p.ToInt64();
        // Heuristic: real pointers are well above small integer range.
        return v > 0x10000 || v < -0x10000;
    }

    private static bool LooksLikeSingleStringFormat(string fmt)
    {
        if (string.IsNullOrEmpty(fmt)) return false;
        int count = 0;
        bool isString = false;
        for (int i = 0; i < fmt.Length - 1; i++)
        {
            if (fmt[i] != '%') continue;
            char n = fmt[i + 1];
            if (n == '%') { i++; continue; }
            count++;
            isString = (n == 's');
            if (count > 1) return false;
        }
        return count == 1 && isString;
    }

    private static bool LooksLikeSingleValueFormat(string fmt)
    {
        if (string.IsNullOrEmpty(fmt)) return false;
        int count = 0;
        bool isString = false;
        for (int i = 0; i < fmt.Length - 1; i++)
        {
            if (fmt[i] != '%') continue;
            char n = fmt[i + 1];
            if (n == '%') { i++; continue; }
            count++;
            isString = (n == 's');
            if (count > 1) return false;
        }
        return count == 1 && !isString;
    }
    private bool EnvironmentCallback(uint cmd, IntPtr data)
    {
        switch (cmd)
        {
            case LibretroNative.RETRO_ENVIRONMENT_GET_CAN_DUPE:
                if (data != IntPtr.Zero)
                    Marshal.WriteByte(data, 0); // false
                return true;

            case LibretroNative.RETRO_ENVIRONMENT_SET_PIXEL_FORMAT:
            {
                if (data == IntPtr.Zero) return false;
                int fmt = Marshal.ReadInt32(data);
                return fmt == LibretroNative.RETRO_PIXEL_FORMAT_XRGB8888;
            }

            case LibretroNative.RETRO_ENVIRONMENT_GET_SYSTEM_DIRECTORY:
                if (data == IntPtr.Zero || _systemDirPtr == IntPtr.Zero) return false;
                Marshal.WriteIntPtr(data, _systemDirPtr);
                return true;

            case LibretroNative.RETRO_ENVIRONMENT_GET_SAVE_DIRECTORY:
                if (data == IntPtr.Zero || _saveDirPtr == IntPtr.Zero) return false;
                Marshal.WriteIntPtr(data, _saveDirPtr);
                return true;

            case LibretroNative.RETRO_ENVIRONMENT_GET_LOG_INTERFACE:
            {
                if (data == IntPtr.Zero) return false;
                _logCb ??= LogCallback;
                var cb = new retro_log_callback { log = Marshal.GetFunctionPointerForDelegate(_logCb) };
                Marshal.StructureToPtr(cb, data, false);
                return true;
            }

            default:
                return false;
        }
    }

    private void VideoRefreshCallback(IntPtr data, uint width, uint height, nuint pitch)
    {
        if (data == IntPtr.Zero || width == 0 || height == 0) return;

        int w = (int)width;
        int h = (int)height;
        int pitchBytes = (int)pitch;
        int minPitch = w * 4;
        if (pitchBytes < minPitch)
            pitchBytes = minPitch; // libretro cores may pass pitch==0; XRGB8888 is 4 bytes/pixel
        int rowPixels = w;
        int needed = w * h * 4;

        lock (_frameLock)
        {
            if (_frameRgba.Length != needed)
                _frameRgba = new byte[needed];

            // XRGB8888 in little-endian memory is bytes [B, G, R, X].
            // Convert to RGBA [R, G, B, 255].
            for (int y = 0; y < h; y++)
            {
                IntPtr row = data + (y * pitchBytes);
                int dstRow = y * w * 4;
                for (int x = 0; x < rowPixels; x++)
                {
                    int src = x * 4;
                    byte b = Marshal.ReadByte(row, src + 0);
                    byte g = Marshal.ReadByte(row, src + 1);
                    byte r = Marshal.ReadByte(row, src + 2);
                    // src+3 is X (unused)
                    int dst = dstRow + x * 4;
                    _frameRgba[dst + 0] = r;
                    _frameRgba[dst + 1] = g;
                    _frameRgba[dst + 2] = b;
                    _frameRgba[dst + 3] = 255;
                }
            }

            _width = w;
            _height = h;
        }
    }

    private static void AudioSampleCallback(short left, short right)
    {
        // Audio not wired in this task; no-op keeps core running.
    }

    private static nuint AudioSampleBatchCallback(IntPtr data, nuint frames)
    {
        // Return frames to indicate they were consumed.
        return frames;
    }

    private static void InputPollCallback()
    {
        // State is sampled atomically in InputStateCallback.
    }

    private short InputStateCallback(uint port, uint device, uint index, uint id)
    {
        if (port != 0 || device != LibretroNative.RETRO_DEVICE_JOYPAD)
            return 0;

        int mask = _padMask;
        return id switch
        {
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_B      => IsPressed(mask, 14) ? (short)1 : (short)0, // Cross
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_Y      => IsPressed(mask, 15) ? (short)1 : (short)0, // Square
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_SELECT => IsPressed(mask, 0)  ? (short)1 : (short)0, // Select
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_START  => IsPressed(mask, 3)  ? (short)1 : (short)0, // Start
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_UP     => IsPressed(mask, 4)  ? (short)1 : (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_DOWN   => IsPressed(mask, 6)  ? (short)1 : (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_LEFT   => IsPressed(mask, 7)  ? (short)1 : (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_RIGHT  => IsPressed(mask, 5)  ? (short)1 : (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_A      => IsPressed(mask, 13) ? (short)1 : (short)0, // Circle
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_X      => IsPressed(mask, 12) ? (short)1 : (short)0, // Triangle
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_L      => IsPressed(mask, 10) ? (short)1 : (short)0, // L1
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_R      => IsPressed(mask, 11) ? (short)1 : (short)0, // R1
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_L2     => IsPressed(mask, 8)  ? (short)1 : (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_R2     => IsPressed(mask, 9)  ? (short)1 : (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_L3     => (short)0,
            LibretroNative.RETRO_DEVICE_ID_JOYPAD_R3     => (short)0,
            _ => 0,
        };
    }

    private static bool IsPressed(int mask, int bit) => (mask & (1 << bit)) != 0;

    public void Pause() => _paused = true;
    public void Resume() => _paused = false;

    public void Reset()
    {
        // retro_reset must run on the emu thread.
        _resetRequested = true;
    }

    public void Stop()
    {
        Thread? thread = _thread;
        if (thread == null) return;

        _stopRequested = true;
        _running = false;

        if (Thread.CurrentThread == thread)
            return; // emu thread is exiting; cleanup happens in EmuThreadMain

        if (thread.IsAlive)
        {
            bool joined;
            try
            {
                joined = thread.Join(5000);
            }
            catch
            {
                joined = false;
            }

            if (!joined)
            {
                // Do NOT clear thread/state: emu thread may still be inside retro_* calls.
                // Starting another core/thread would violate the single-thread invariant.
                throw new InvalidOperationException("Timeout ao parar o thread LRPS2; sessão anterior ainda está ativa e não é seguro iniciar outra.");
            }
        }

        _thread = null;
        _gameLoaded = false;
        _paused = false;
        _stopRequested = false;
    }

    public TelemetrySnapshot GetTelemetrySnapshot()
    {
        lock (_frameLock)
        {
            return new TelemetrySnapshot
            {
                Running = _running,
                Paused = _paused,
                Mode = _mode,
                Title = _title,
                Serial = _serial,
                FilePath = _path,
                Fps = Math.Round(_fps, 2),
                Mips = 0,
                Pc = 0,
                TotalInstructions = 0,
                TotalCycles = 0,
                FrameCount = _frameCount,
                GifPackets = 0,
                DrawCalls = 0,
                DmaQwords = 0,
                SyscallCount = 0,
                Width = _width,
                Height = _height,
                Upscale = _upscale,
                ElapsedSeconds = _running ? (int)(DateTimeOffset.UtcNow - _startedAt).TotalSeconds : 0,
                GprPreview = Array.Empty<uint>(),
                KernelLog = Array.Empty<string>(),
            };
        }
    }

    public (int Width, int Height, byte[] Rgba) SnapshotFramebuffer()
    {
        lock (_frameLock)
        {
            if (_frameRgba.Length == 0)
            {
                int w = _width > 0 ? _width : 640;
                int h = _height > 0 ? _height : 480;
                return (w, h, new byte[w * h * 4]);
            }

            var copy = new byte[_frameRgba.Length];
            Buffer.BlockCopy(_frameRgba, 0, copy, 0, _frameRgba.Length);
            return (_width, _height, copy);
        }
    }

    public byte[] ExportPng()
    {
        var (w, h, rgba) = SnapshotFramebuffer();
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            byte[] bgra = new byte[rgba.Length];
            for (int i = 0; i < rgba.Length; i += 4)
            {
                bgra[i] = rgba[i + 2];     // B
                bgra[i + 1] = rgba[i + 1]; // G
                bgra[i + 2] = rgba[i];     // R
                bgra[i + 3] = rgba[i + 3]; // A
            }
            Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public void SetPadState(ushort mask, byte lx, byte ly, byte rx, byte ry)
    {
        _padMask = mask;
        _padLx = lx;
        _padLy = ly;
        _padRx = rx;
        _padRy = ry;
    }

    public string GetSaveStatePath(int slot, string? serialOverride = null)
    {
        string s = string.IsNullOrWhiteSpace(serialOverride) ? (_serial.Length > 0 ? _serial : "PCS5-DISC") : serialOverride;
        string safe = string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        return Path.Combine(_saveStatesDir, $"{safe}.{slot:00}.pcs5s");
    }

    private string GetLegacySaveStatePath(int slot, string? serialOverride = null)
    {
        string s = string.IsNullOrWhiteSpace(serialOverride) ? (_serial.Length > 0 ? _serial : "PCS5-DISC") : serialOverride;
        string safe = string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        return Path.Combine(_saveStatesDir, $"{safe}.{slot:00}.pcs5state");
    }

    public (bool ok, string path, string error) SaveState(int slot)
    {
        if (!_running || _core == null || !_gameLoaded)
            return (false, "", "Nenhum jogo ativo no LRPS2.");

        string path = GetSaveStatePath(slot);
        try
        {
            byte[]? data = null;
            RunOnEmuThread(() =>
            {
                nuint size = _core.retro_serialize_size();
                if (size == 0 || size > int.MaxValue)
                    throw new InvalidOperationException("Savestate nao suportado pelo core LRPS2 (serialize_size=0).");

                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (!_core.retro_serialize(buf, size))
                        throw new InvalidOperationException("retro_serialize falhou.");
                    data = new byte[(int)size];
                    Marshal.Copy(buf, data, 0, (int)size);
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            });

            if (data == null) return (false, "", "Falha ao serializar estado.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
            return (true, path, "");
        }
        catch (Exception ex)
        {
            return (false, "", ex.Message);
        }
    }

    public (bool ok, string error) LoadState(int slot)
    {
        if (!_running || _core == null || !_gameLoaded)
            return (false, "Nenhum jogo ativo no LRPS2.");

        string path = GetSaveStatePath(slot);
        if (!File.Exists(path))
        {
            string legacy = GetLegacySaveStatePath(slot);
            if (File.Exists(legacy)) path = legacy;
            else return (false, $"Slot {slot + 1} vazio para {_serial}.");
        }

        try
        {
            byte[] data = File.ReadAllBytes(path);
            RunOnEmuThread(() =>
            {
                IntPtr buf = Marshal.AllocHGlobal(data.Length);
                try
                {
                    Marshal.Copy(data, 0, buf, data.Length);
                    if (!_core.retro_unserialize(buf, (nuint)data.Length))
                        throw new InvalidOperationException("retro_unserialize falhou (savestate incompativel ou corrompido).");
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            });
            return (true, "");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private void RunOnEmuThread(Action action)
    {
        if (_thread != null && Thread.CurrentThread == _thread)
        {
            action();
            return;
        }

        if (!_running || _thread == null || !_thread.IsAlive)
            throw new InvalidOperationException("Thread de emulação LRPS2 não está ativa.");

        using var done = new ManualResetEventSlim(false);
        Exception? error = null;
        lock (_actionLock)
        {
            _actions.Enqueue(() =>
            {
                try { action(); }
                catch (Exception ex) { error = ex; }
                finally { done.Set(); }
            });
        }

        // Wake the loop if paused so it can drain actions.
        // (Loop drains actions even when paused, but sleeps 16ms; acceptable.)
        if (!done.Wait(TimeSpan.FromSeconds(10)))
            throw new TimeoutException("Ação no thread LRPS2 expirou.");
        if (error != null)
            throw new InvalidOperationException(error.Message, error);
    }

    private void DrainActionsOnEmuThread()
    {
        while (true)
        {
            Action? action = null;
            lock (_actionLock)
            {
                if (_actions.Count > 0)
                    action = _actions.Dequeue();
            }
            if (action == null) break;
            try { action(); }
            catch
            {
                // Individual action errors are reported by RunOnEmuThread; never kill the loop.
            }
        }
    }

    private void PinDirectoryStrings()
    {
        FreePinnedDirectoryStrings();

        // Libretro expects UTF-8 const char* for system/save directory.
        byte[] sysBytes = System.Text.Encoding.UTF8.GetBytes(_systemDir + "\0");
        _systemDirHandle = GCHandle.Alloc(sysBytes, GCHandleType.Pinned);
        _systemDirPtr = _systemDirHandle.AddrOfPinnedObject();

        byte[] saveBytes = System.Text.Encoding.UTF8.GetBytes(_saveDir + "\0");
        _saveDirHandle = GCHandle.Alloc(saveBytes, GCHandleType.Pinned);
        _saveDirPtr = _saveDirHandle.AddrOfPinnedObject();
    }

    private void FreePinnedDirectoryStrings()
    {
        if (_systemDirHandle.IsAllocated) _systemDirHandle.Free();
        if (_saveDirHandle.IsAllocated) _saveDirHandle.Free();
        _systemDirPtr = IntPtr.Zero;
        _saveDirPtr = IntPtr.Zero;
    }

    private void EnsureBiosPresent()
    {
        // Fallback-only: server preflight (Lrps2BiosSetup.EnsureBios) is authoritative.
        // This keeps direct engine use/diagnostics safe when server preflight was not used.
        // LRPS2/PCSX2 libretro expects BIOS under <systemDir>/pcsx2/bios/.
        string targetBiosDir = Path.Combine(_systemDir, "pcsx2", "bios");
        Directory.CreateDirectory(targetBiosDir);

        if (Directory.EnumerateFiles(targetBiosDir, "*.bin").Any())
            return;

        string? source = ResolveBiosSourceDirectory();
        if (source == null || !Directory.Exists(source))
        {
            throw new FileNotFoundException(
                "BIOS de PS2 não encontrada. Coloque os arquivos .bin em " +
                $"'{targetBiosDir}' ou configure a pasta de BIOS (ex.: C:\\Users\\fabya\\Downloads\\BIOS PS2).");
        }

        var bins = Directory.GetFiles(source, "*.bin", SearchOption.TopDirectoryOnly);
        if (bins.Length == 0)
        {
            throw new FileNotFoundException(
                $"Nenhum arquivo .bin de BIOS encontrado em '{source}'. " +
                $"Copie a BIOS para '{targetBiosDir}'.");
        }

        foreach (string bin in bins)
        {
            string dest = Path.Combine(targetBiosDir, Path.GetFileName(bin));
            if (!File.Exists(dest))
                File.Copy(bin, dest, overwrite: false);
        }
    }

    private string? ResolveBiosSourceDirectory()
    {
        if (!string.IsNullOrWhiteSpace(BiosSourceDirectory) && Directory.Exists(BiosSourceDirectory))
            return BiosSourceDirectory;

        // Known local path per project constraints.
        string known = @"C:\Users\fabya\Downloads\BIOS PS2";
        if (Directory.Exists(known)) return known;

        return null;
    }

    private static IntPtr AllocUtf8(string value)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value + "\0");
        IntPtr ptr = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return ptr;
    }

    private void SafeUnloadAndDeinitOnEmuThread()
    {
        try
        {
            if (_core != null && _gameLoaded)
            {
                _core.retro_unload_game();
                _gameLoaded = false;
            }
        }
        catch { /* best-effort cleanup */ }

        try
        {
            if (_core != null)
            {
                _core.retro_deinit();
            }
        }
        catch { /* best-effort cleanup */ }

        try
        {
            _core?.Dispose();
        }
        catch { /* best-effort cleanup */ }
        finally
        {
            _core = null;
        }
    }

    public void Dispose()
    {
        try
        {
            Stop();
        }
        catch
        {
            // Best-effort dispose: do not free pinned strings/core state if the emu thread
            // is still alive, as that would race with native callbacks.
            return;
        }

        FreePinnedDirectoryStrings();
    }
}


