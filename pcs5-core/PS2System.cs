// language: C#, file: pcs5-core/PS2System.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Diagnostics;
using PCS5.Core.Cpu;
using PCS5.Core.Hardware;
using PCS5.Core.Kernel;
using PCS5.Core.Memory;
using PCS5.Core.State;
using System.Threading;

namespace PCS5.Core;

public sealed class TelemetrySnapshot
{
    public bool Running { get; init; }
    public bool Paused { get; init; }
    public string Mode { get; init; } = "idle";
    public string Title { get; init; } = "";
    public string Serial { get; init; } = "";
    public string FilePath { get; init; } = "";
    public double Fps { get; init; }
    public double Mips { get; init; }
    public uint Pc { get; init; }
    public long TotalInstructions { get; init; }
    public long TotalCycles { get; init; }
    public long FrameCount { get; init; }
    public long GifPackets { get; init; }
    public long DrawCalls { get; init; }
    public long DmaQwords { get; init; }
    public long SyscallCount { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int Upscale { get; init; }
    public int ElapsedSeconds { get; init; }
    public uint[] GprPreview { get; init; } = Array.Empty<uint>();
    public string[] KernelLog { get; init; } = Array.Empty<string>();
    public string ActiveRenderer { get; init; } = "Software";
    public ushort RumbleStrong { get; init; }
    public ushort RumbleWeak { get; init; }
    public long AudioFramesPlayed { get; init; }
    public bool Turbo { get; init; }
}

public sealed class PS2System : IDisposable, IEmulatorEngine
{
    public readonly IntcAndTimers Intc = new();
    public readonly GsRenderer Gs = new();
    public readonly Gif Gif;
    public readonly Dmac Dmac;
    public readonly IopSifPad SifPad = new();
    public readonly VuUnits Vu = new();
    public readonly Spu2 Spu2;  // NEW: SPU2 audio
    public readonly IopCpu IopCpu;  // NEW: Full IOP CPU
    public readonly IopSif IopSif;  // NEW: IOP SIF communication
    public readonly SifRpcHle SifRpc;  // NEW: SIF RPC HLE
    public readonly CdvdDrive Cdvd;  // Enhanced CDVD
    public readonly PS2Bus Bus;
    public readonly HleKernel Kernel;
    public readonly R5900Cpu Cpu;

    private readonly object _stateLock = new();
    private Thread? _emuThread;
    private volatile bool _running;
    private volatile bool _paused;
    private string _mode = "idle";
    private string _title = "";
    private string _serial = "";
    private string _filePath = "";
    private long _frameCount;
    private double _currentFps;
    private double _currentMips;
    private DateTimeOffset _startedAt;
    private string _saveStatesDir = "";
    private int _targetFps = 60;
    private bool _frameLimiter = true;
    private double _speedMultiplier = 1.0;
    private volatile bool _turbo;

    public bool IsTurbo => _turbo;
    public void SetTurbo(bool enabled) => _turbo = enabled;

    public bool IsRunning => _running;
    public bool IsPaused => _paused;
    public string ActiveTitle => _title;
    public string ActiveSerial => _serial;
    public string ActivePath => _filePath;

    public PS2System()
    {
        Gif = new Gif(Gs);
        Vu = new VuUnits();
        var vif0 = new VifUnit(0, Vu.Vu0Code, Vu.Vu0Data, Vu, Gif);
        var vif1 = new VifUnit(1, Vu.Vu1Code, Vu.Vu1Data, Vu, Gif);
        SifRpc = new SifRpcHle();
        Dmac = new Dmac(vif0, vif1, Gif, Intc, SifRpc);
        Bus = new PS2Bus(Intc, Dmac, vif0, vif1, Gif, Gs, SifPad);
        Dmac.AttachBus(Bus);
        IopSif = new IopSif();
        Cdvd = new CdvdDrive();
        IopCpu = new IopCpu(Bus, IopSif, Cdvd); // IOP with full devices
        Spu2 = new Spu2(); // SPU2 audio
        Kernel = new HleKernel(Bus, Gs, Intc, SifPad, SifRpc); // 5 params
        Cpu = new R5900Cpu(Bus, Kernel, Vu, Intc, Dmac); // 5 params
    }

    public void Configure(string saveStatesDir, int upscale = 1, bool frameLimiter = true, double speedMultiplier = 1.0, string? renderer = "Software")
    {
        _saveStatesDir = saveStatesDir;
        Gs.SetRenderer(GsRenderer.ParseType(renderer), 640, 448, upscale);
        _frameLimiter = frameLimiter;
        _speedMultiplier = Math.Clamp(speedMultiplier, 0.25, 4.0);
    }

    public (bool ok, string error) BootBuiltinDemo()
    {
        Stop();
        lock (_stateLock)
        {
            ResetHardware(keepBios: true);
            byte[] elf = BuiltinDemoRom.BuildDemoElf();
            var res = IsoElfLoader.LoadElf(elf, Bus);
            if (!res.Ok) return (false, res.Error);

            Cpu.Reset(res.EntryPoint);
            _mode = "demo";
            _title = "PCS5 Tech Demo (MIPS R5900)";
            _serial = "PCS5-DEMO";
            _filePath = "builtin://pcs5-tech-demo";
            Bus.LogKernel($"Booted Builtin MIPS R5900 Tech Demo @ 0x{res.EntryPoint:X8}");
            StartThread();
            return (true, "");
        }
    }

    public (bool ok, string error) BootElf(string elfPath, string? title = null, string? serial = null)
    {
        if (!File.Exists(elfPath)) return (false, "Arquivo ELF não encontrado.");
        byte[] elfBytes = File.ReadAllBytes(elfPath);

        Stop();
        lock (_stateLock)
        {
            ResetHardware(keepBios: true);
            var res = IsoElfLoader.LoadElf(elfBytes, Bus);
            if (!res.Ok) return (false, res.Error);

            Cpu.Reset(res.EntryPoint);
            _mode = "elf";
            _title = title ?? Path.GetFileNameWithoutExtension(elfPath);
            _serial = serial ?? "PS2-ELF";
            _filePath = elfPath;
            Bus.LogKernel($"Loaded ELF {Path.GetFileName(elfPath)} -> Entry 0x{res.EntryPoint:X8} ({res.SegmentsLoaded} segments)");
            StartThread();
            return (true, "");
        }
    }

    public (bool ok, string error) BootIso(string isoPath, string? biosPath = null, string? title = null)
    {
        if (!File.Exists(isoPath)) return (false, "Imagem ISO não encontrada.");

        if (!string.IsNullOrEmpty(biosPath) && File.Exists(biosPath))
        {
            Bus.LoadBios(File.ReadAllBytes(biosPath));
        }

        var (ok, serial, bootPath, elfBytes, error) = IsoElfLoader.ExtractBootElfFromIso(isoPath);
        if (!ok || elfBytes == null)
        {
            return (false, error);
        }

        Stop();
        lock (_stateLock)
        {
            ResetHardware(keepBios: true);
            var res = IsoElfLoader.LoadElf(elfBytes, Bus);
            if (!res.Ok) return (false, res.Error);

            Cpu.Reset(res.EntryPoint);
            _mode = "iso";
            _title = title ?? Path.GetFileNameWithoutExtension(isoPath);
            _serial = serial;
            _filePath = isoPath;
            Bus.LogKernel($"ISO9660 {serial}: {bootPath} -> Entry 0x{res.EntryPoint:X8}");
            StartThread();
            return (true, "");
        }
    }

    public (bool ok, string error) BootBios(string biosPath)
    {
        if (!File.Exists(biosPath)) return (false, "Arquivo de BIOS PS2 não encontrado.");
        byte[] biosBytes = File.ReadAllBytes(biosPath);

        Stop();
        lock (_stateLock)
        {
            ResetHardware(keepBios: false);
            Bus.LoadBios(biosBytes);
            // Reset IOP with BIOS
            IopCpu.Reset();
            Spu2.Reset(); // Reset SPU2
            IopSif.Reset(); // Reset SIF
            SifRpc.Reset(); // Reset RPC
            Cdvd.Reset(); // Reset CDVD
            Cpu.Reset(0xBFC00000u);
            _mode = "bios";
            _title = $"BIOS PS2 ({Path.GetFileName(biosPath)})";
            _serial = "BIOS";
            _filePath = biosPath;
            Bus.LogKernel($"BIOS carregada ({biosBytes.Length / 1024} KB) -> Reset Vector 0xBFC00000");
            StartThread();
            return (true, "");
        }
    }

    public void Pause() => _paused = true;
    public void Resume() => _paused = false;

    public void Reset()
    {
        string mode = _mode;
        string path = _filePath;
        string title = _title;
        string serial = _serial;
        if (mode == "demo") BootBuiltinDemo();
        else if (mode == "elf") BootElf(path, title, serial);
        else if (mode == "iso") BootIso(path, null, title);
        else if (mode == "bios") BootBios(path);
    }

    public void Stop()
    {
        _running = false;
        _paused = false;
        var t = _emuThread;
        if (t != null && t.IsAlive && Thread.CurrentThread != t)
        {
            t.Join(1200);
        }
        _emuThread = null;
        _mode = "idle";
    }

    public string GetSaveStatePath(int slot, string? serialOverride = null)
    {
        string s = string.IsNullOrWhiteSpace(serialOverride) ? (_serial.Length > 0 ? _serial : "PCS5-DISC") : serialOverride;
        string safe = string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        return Path.Combine(_saveStatesDir, $"{safe}.{slot:00}.pcs5s");
    }

    public (bool ok, string path, string error) SaveState(int slot)
    {
        if (!_running || string.IsNullOrEmpty(_saveStatesDir))
            return (false, "", "Nenhum jogo ativo no PCS5.");

        string path = GetSaveStatePath(slot);
        lock (_stateLock)
        {
            SaveStateManager.Save(path, _serial, Cpu, Bus, Gs, Dmac, Intc, IopCpu, Spu2);
        }
        Bus.LogKernel($"Save State salvo no Slot {slot + 1} ({Path.GetFileName(path)})");
        return (true, path, "");
    }

    public (bool ok, string error) LoadState(int slot)
    {
        if (string.IsNullOrEmpty(_saveStatesDir))
            return (false, "Pasta de Save States não configurada.");

        string path = GetSaveStatePath(slot);
        if (!File.Exists(path))
            return (false, $"Slot {slot + 1} vazio para {_serial}.");

        lock (_stateLock)
        {
            SaveStateManager.Load(path, Cpu, Bus, Gs, Dmac, Intc, IopCpu, Spu2);
        }
        Bus.LogKernel($"Save State carregado do Slot {slot + 1}");
        return (true, "");
    }

    public void StepFrameSync()
    {
        lock (_stateLock)
        {
            ExecuteSingleFrame();
        }
    }

    private void ResetHardware(bool keepBios)
    {
        Intc.Reset();
        Gs.Reset();
        Gif.Reset();
        Dmac.Reset();
        SifPad.Reset();
        Vu.Reset();
        IopCpu.Reset(); // Reset full IOP CPU
        Spu2.Reset(); // Reset SPU2 audio
        IopSif.Reset(); // Reset IOP SIF
        SifRpc.Reset(); // Reset SIF RPC
        Cdvd.Reset(); // Reset CDVD
        Bus.Reset(keepBios);
        Kernel.Reset();
        _frameCount = 0;
        _currentFps = 0;
        _currentMips = 0;
    }

    private void StartThread()
    {
        _paused = false;
        _running = true;
        _startedAt = DateTimeOffset.UtcNow;
        _emuThread = new Thread(EmulationLoop)
        {
            IsBackground = true,
            Name = "PCS5-EE-Loop",
        };
        _emuThread.Start();
    }

    private void EmulationLoop()
    {
        var sw = Stopwatch.StartNew();
        long lastMetricMs = 0;
        long lastMetricFrames = 0;
        long lastMetricInsns = 0;

        while (_running)
        {
            if (_paused)
            {
                Thread.Sleep(16);
                continue;
            }

            long frameStartMs = sw.ElapsedMilliseconds;
            lock (_stateLock)
            {
                ExecuteSingleFrame();
            }

            long elapsedTotal = sw.ElapsedMilliseconds;
            if (elapsedTotal - lastMetricMs >= 500)
            {
                double dtSec = (elapsedTotal - lastMetricMs) / 1000.0;
                _currentFps = Math.Round((_frameCount - lastMetricFrames) / dtSec, 1);
                _currentMips = Math.Round(((Cpu.TotalInstructions - lastMetricInsns) / 1_000_000.0) / dtSec, 2);
                lastMetricMs = elapsedTotal;
                lastMetricFrames = _frameCount;
                lastMetricInsns = Cpu.TotalInstructions;
            }

            if (_frameLimiter && !_turbo)
            {
                double targetMs = (1000.0 / _targetFps) / _speedMultiplier;
                int sleepMs = (int)Math.Floor(targetMs - (sw.ElapsedMilliseconds - frameStartMs));
                if (sleepMs > 0) Thread.Sleep(sleepMs);
            }
        }
    }

    private void ExecuteSingleFrame()
    {
        Cpu.FrameYieldRequested = false;
        const int MaxInstructionsPerFrame = 250_000;
        for (int i = 0; i < MaxInstructionsPerFrame; i++)
        {
            if (Kernel.Exited || Cpu.FrameYieldRequested) break;
            
            // Step IOP CPU - this handles BIOS boot and device registers
            IopCpu.Step();
            
            // Step SPU2 audio
            // Spu2.Mix(...) - would mix audio into buffer
            
            Cpu.Step();
            if ((i & 0xFF) == 0) Intc.StepBusCycles(128);
        }

        // Process SPU2 audio mixing for this frame
        // var mixed = Spu2.Mix(frameSampleCount);
        
        Intc.Raise(IntcAndTimers.INTC_VBLANK_START);
        Gs.BeginVBlank();
        Kernel.OnVBlank(Cpu);
        _frameCount++;
    }

    public (int Width, int Height, byte[] Rgba) SnapshotFramebuffer() => Gs.SnapshotFramebuffer();
    public byte[] ExportPng() => Gs.ExportPng();
    public void SetPadState(ushort mask, byte lx, byte ly, byte rx, byte ry) => SifPad.SetPadState(mask, lx, ly, rx, ry);

    public TelemetrySnapshot GetTelemetrySnapshot()
    {
        uint[] gpr = new uint[16];
        for (int i = 0; i < 16; i++) gpr[i] = (uint)(Cpu.GprLo[i] & 0xFFFFFFFF);

        return new TelemetrySnapshot
        {
            Running = _running,
            Paused = _paused,
            Mode = _mode,
            Title = _title,
            Serial = _serial,
            FilePath = _filePath,
            Fps = _currentFps,
            Mips = _currentMips,
            Pc = Cpu.Pc,
            TotalInstructions = Cpu.TotalInstructions,
            TotalCycles = Cpu.TotalCycles,
            FrameCount = _frameCount,
            GifPackets = Gif.PacketsProcessed,
            DrawCalls = Gs.DrawCallCount,
            DmaQwords = Dmac.TotalDmaQwords,
            SyscallCount = Kernel.SyscallCount,
            Width = Gs.FrameWidth,
            Height = Gs.FrameHeight,
            Upscale = Gs.UpscaleFactor,
            ElapsedSeconds = _running ? (int)(DateTimeOffset.UtcNow - _startedAt).TotalSeconds : 0,
            GprPreview = gpr,
            KernelLog = Bus.GetKernelLogSnapshot(),
            ActiveRenderer = Gs.GetRendererName(),
            Turbo = _turbo,
        };
    }

    public void Dispose()
    {
        Stop();
        Gs.Dispose();
        Spu2.Dispose();
        Cdvd.Dispose();
    }
}