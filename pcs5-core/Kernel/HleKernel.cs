// language: C#, file: pcs5-core/Kernel/HleKernel.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Text;
using PCS5.Core.Cpu;
using PCS5.Core.Hardware;
using PCS5.Core.Memory;

namespace PCS5.Core.Kernel;

public sealed class HleKernel
{
    private sealed class HleThread
    {
        public int Id;
        public uint Entry;
        public uint StackTop;
        public uint Gp;
        public int Priority;
        public ulong Arg;
        public uint Pc;
        public ulong Sp;
        public bool Ready;
        public bool Sleeping;
        public int WaitingSemaId;
    }

    private sealed class IntcHandlerEntry
    {
        public int Id;
        public int Cause;
        public uint HandlerAddr;
        public uint Arg;
        public bool Enabled;
    }

    private readonly PS2Bus _bus;
    private readonly GsRenderer _gs;
    private readonly IntcAndTimers _intc;
    private readonly IopSifPad _sif;
    private readonly SifRpcHle _sifRpc;

    private readonly Dictionary<int, HleThread> _threads = new();
    private int _currentThreadId = 1;
    private int _nextThreadId = 2;

    private readonly Dictionary<int, (int count, int maxCount)> _semas = new();
    private int _nextSemaId = 1;

    private readonly List<IntcHandlerEntry> _intcHandlers = new();
    private readonly List<IntcHandlerEntry> _dmacHandlers = new();
    private int _nextHandlerId = 1;

    private uint _gsImr = 0xFF00;
    private uint _vsyncFlagPtr;
    private uint _vsyncFlagPtr2;
    private uint _heapBase = 0x00800000;
    private uint _heapEnd = 0x01E00000;

    public long SyscallCount { get; private set; }
    public bool Exited { get; private set; }
    public int ActiveThreadCount => _threads.Count;

    public HleKernel(PS2Bus bus, GsRenderer gs, IntcAndTimers intc, IopSifPad sif, SifRpcHle sifRpc)
    {
        _bus = bus;
        _gs = gs;
        _intc = intc;
        _sif = sif;
        _sifRpc = sifRpc;
    }

    public void Reset(uint elfHighAddr = 0x00800000)
    {
        _threads.Clear();
        _threads[1] = new HleThread
        {
            Id = 1,
            Priority = 1,
            Ready = true,
            Sp = 0x01FF0000UL,
            Gp = 0x01000000u,
        };
        _currentThreadId = 1;
        _nextThreadId = 2;
        _semas.Clear();
        _nextSemaId = 1;
        _intcHandlers.Clear();
        _dmacHandlers.Clear();
        _nextHandlerId = 1;
        _gsImr = 0xFF00;
        _vsyncFlagPtr = 0;
        _vsyncFlagPtr2 = 0;
        _heapBase = Math.Max(0x00200000u, (elfHighAddr + 0xFFF) & ~0xFFFu);
        _heapEnd = 0x01E00000u;
        SyscallCount = 0;
        Exited = false;
    }

    public void HandleSyscall(R5900Cpu cpu)
    {
        SyscallCount++;
        int raw = (int)(cpu.GprLo[3] & 0xFFFFFFFF);
        int num = raw < 0 ? -raw : raw;

        ulong a0 = cpu.GprLo[4];
        ulong a1 = cpu.GprLo[5];
        ulong a2 = cpu.GprLo[6];
        ulong a3 = cpu.GprLo[7];

        switch (num)
        {
            case 0x01: // ResetEE
                cpu.GprLo[2] = 0;
                break;

            case 0x02: // SetGsCrt(interlace, mode, ffmd)
            {
                int mode = (int)a1;
                int w = 640;
                int h = mode == 3 ? 512 : 448;
                _gs.SetInternalResolution(w, h, _gs.UpscaleFactor);
                _bus.LogKernel($"HLE SetGsCrt(interlace={a0}, mode={mode}, ffmd={a2}) -> {w}x{h}");
                cpu.GprLo[2] = 0;
                break;
            }

            case 0x04: // Exit
            case 0x06: // LoadExecPS2
                Exited = true;
                _bus.LogKernel($"HLE Exit({a0})");
                break;

            case 0x10: // AddIntcHandler(cause, handler, next, arg)
            {
                int id = _nextHandlerId++;
                _intcHandlers.Add(new IntcHandlerEntry
                {
                    Id = id,
                    Cause = (int)a0,
                    HandlerAddr = (uint)a1,
                    Arg = (uint)a3,
                    Enabled = true,
                });
                cpu.GprLo[2] = (ulong)id;
                break;
            }

            case 0x11: // RemoveIntcHandler
                _intcHandlers.RemoveAll(h => h.Id == (int)a1);
                cpu.GprLo[2] = 0;
                break;

            case 0x12: // AddDmacHandler(channel, handler, next, arg)
            {
                int id = _nextHandlerId++;
                _dmacHandlers.Add(new IntcHandlerEntry
                {
                    Id = id,
                    Cause = (int)a0,
                    HandlerAddr = (uint)a1,
                    Arg = (uint)a3,
                    Enabled = true,
                });
                cpu.GprLo[2] = (ulong)id;
                break;
            }

            case 0x13: // RemoveDmacHandler
                _dmacHandlers.RemoveAll(h => h.Id == (int)a1);
                cpu.GprLo[2] = 0;
                break;

            case 0x14: // EnableIntc
            case 0x15: // DisableIntc
                cpu.GprLo[2] = 1;
                break;

            case 0x16: // EnableDmac
            case 0x17: // DisableDmac
                cpu.GprLo[2] = 1;
                break;

            case 0x20: // CreateThread(ee_thread_t*)
            {
                int id = _nextThreadId++;
                uint param = (uint)a0;
                uint func = _bus.Read32(param + 4);
                uint stack = _bus.Read32(param + 8);
                uint stackSize = _bus.Read32(param + 12);
                uint gp = _bus.Read32(param + 16);
                int prio = (int)_bus.Read32(param + 20);
                _threads[id] = new HleThread
                {
                    Id = id,
                    Entry = func,
                    StackTop = stack + stackSize,
                    Gp = gp != 0 ? gp : (uint)cpu.GprLo[28],
                    Priority = prio,
                    Pc = func,
                    Sp = stack + stackSize,
                    Ready = false,
                };
                cpu.GprLo[2] = (ulong)id;
                break;
            }

            case 0x22: // StartThread(tid, arg)
            {
                int tid = (int)a0;
                if (_threads.TryGetValue(tid, out var th))
                {
                    th.Arg = a1;
                    th.Ready = true;
                    th.Sleeping = false;
                }
                cpu.GprLo[2] = a0;
                break;
            }

            case 0x23: // ExitThread
            case 0x24: // ExitDeleteThread
                if (_currentThreadId == 1) Exited = true;
                else
                {
                    _threads.Remove(_currentThreadId);
                    SwitchToNextReadyThread(cpu);
                }
                break;

            case 0x29: // ChangeThreadPriority
                if (_threads.TryGetValue((int)a0, out var cth))
                {
                    int old = cth.Priority;
                    cth.Priority = (int)a1;
                    cpu.GprLo[2] = (ulong)old;
                }
                else cpu.GprLo[2] = 0;
                break;

            case 0x2B: // RotateThreadReadyQueue
                SwitchToNextReadyThread(cpu);
                cpu.GprLo[2] = 0;
                break;

            case 0x2F: // GetThreadId
                cpu.GprLo[2] = (ulong)_currentThreadId;
                break;

            case 0x30: // ReferThreadStatus
                cpu.GprLo[2] = 1;
                break;

            case 0x32: // SleepThread
                if (_threads.TryGetValue(_currentThreadId, out var sth))
                {
                    sth.Sleeping = true;
                    if (!SwitchToNextReadyThread(cpu))
                    {
                        cpu.FrameYieldRequested = true;
                        sth.Sleeping = false;
                    }
                }
                cpu.GprLo[2] = 0;
                break;

            case 0x33: // WakeupThread
            case 0x34: // iWakeupThread
                if (_threads.TryGetValue((int)a0, out var wth)) wth.Sleeping = false;
                cpu.GprLo[2] = 1;
                break;

            case 0x3A: // SetMemoryMode
                cpu.GprLo[2] = 0;
                break;

            case 0x3C: // SetupThread(gp, stack, stackSize, args, root) -> returns stack top
            {
                uint gp = (uint)a0;
                uint stack = (uint)a1;
                int stackSize = (int)a2;
                uint spTop = (stack != 0 && stack != 0xFFFFFFFFu && stackSize > 0)
                    ? (stack + (uint)stackSize)
                    : 0x01FF0000u;
                if (gp != 0) cpu.GprLo[28] = gp;
                if (_threads.TryGetValue(1, out var mainTh))
                {
                    mainTh.Sp = spTop;
                    mainTh.Gp = (uint)cpu.GprLo[28];
                }
                _bus.LogKernel($"HLE SetupThread -> SP=0x{spTop:X8} GP=0x{cpu.GprLo[28]:X8}");
                cpu.GprLo[2] = spTop;
                break;
            }

            case 0x3D: // SetupHeap(heapStart, heapSize)
            {
                uint start = (uint)a0;
                int size = (int)a1;
                uint end = (start != 0 && size > 0) ? start + (uint)size : _heapEnd;
                _heapEnd = Math.Min(end, 0x01FE0000u);
                cpu.GprLo[2] = _heapEnd;
                break;
            }

            case 0x3E: // EndOfHeap
                cpu.GprLo[2] = _heapEnd;
                break;

            case 0x40: // CreateSema(ee_sema_t*)
            {
                int id = _nextSemaId++;
                int initCount = (int)_bus.Read32((uint)a0 + 4);
                int maxCount = Math.Max(1, (int)_bus.Read32((uint)a0 + 8));
                _semas[id] = (initCount, maxCount);
                cpu.GprLo[2] = (ulong)id;
                break;
            }

            case 0x41: // DeleteSema
                _semas.Remove((int)a0);
                cpu.GprLo[2] = 0;
                break;

            case 0x42: // SignalSema
            case 0x43: // iSignalSema
            {
                int id = (int)a0;
                if (_semas.TryGetValue(id, out var s))
                    _semas[id] = (Math.Min(s.maxCount, s.count + 1), s.maxCount);
                else
                    _semas[id] = (1, 1);

                foreach (var th in _threads.Values)
                {
                    if (th.WaitingSemaId == id) th.WaitingSemaId = 0;
                }
                cpu.GprLo[2] = (ulong)id;
                break;
            }

            case 0x44: // WaitSema
            case 0x45: // PollSema
            {
                int id = (int)a0;
                var s = _semas.GetValueOrDefault(id, (1, 1));
                if (s.Item1 > 0)
                {
                    _semas[id] = (s.Item1 - 1, s.Item2);
                    cpu.GprLo[2] = (ulong)id;
                }
                else if (num == 0x45)
                {
                    cpu.GprLo[2] = unchecked((ulong)-1L);
                }
                else
                {
                    if (_threads.TryGetValue(_currentThreadId, out var cur)) cur.WaitingSemaId = id;
                    if (!SwitchToNextReadyThread(cpu))
                    {
                        cpu.FrameYieldRequested = true;
                        if (cur != null) cur.WaitingSemaId = 0;
                    }
                    cpu.GprLo[2] = (ulong)id;
                }
                break;
            }

            case 0x46: // ReferSemaStatus
                cpu.GprLo[2] = (ulong)a0;
                break;

            case 0x64: // FlushCache
                cpu.GprLo[2] = 0;
                break;

            case 0x70: // GsGetIMR
                cpu.GprLo[2] = _gsImr;
                break;

            case 0x71: // GsPutIMR
            {
                ulong prev = _gsImr;
                _gsImr = (uint)a0;
                cpu.GprLo[2] = prev;
                break;
            }

            case 0x73: // SetVSyncFlag(ptr1, ptr2)
                _vsyncFlagPtr = (uint)a0;
                _vsyncFlagPtr2 = (uint)a1;
                cpu.GprLo[2] = 0;
                break;

            case 0x76: // SifDmaStat
                cpu.GprLo[2] = 0; // Always completed
                break;

            case 0x77: // SifSetDma(SifDmaTransfer_t* sdd, int len)
            {
                uint sdd = (uint)a0;
                int len = Math.Clamp((int)a1, 0, 32);
                for (int i = 0; i < len; i++)
                {
                    uint entry = sdd + (uint)(i * 16);
                    uint src = _bus.Read32(entry + 0);
                    uint size = _bus.Read32(entry + 8);
                    if (src != 0 && size > 0) _sifRpc.ProcessSif1Packet(src, size);
                }
                cpu.GprLo[2] = 1;
                break;
            }

            case 0x78: // SifStopDma
                cpu.GprLo[2] = 0;
                break;

            case 0x79: // SifSetReg
                _sif.WriteSifRegister((uint)a0, (uint)a1);
                cpu.GprLo[2] = 1;
                break;

            case 0x7A: // SifGetReg
                cpu.GprLo[2] = (uint)a0 == 4 ? _sif.SmFlg : _sif.ReadSifRegister((uint)a0);
                break;

            case 0x7F: // GetMemorySize
                cpu.GprLo[2] = PS2Bus.RamSize;
                break;

            case 0x90: // PCS5 HLE Custom: Write stdout string (a0 = vaddr)
            {
                uint ptr = (uint)a0;
                var sb = new StringBuilder();
                for (int i = 0; i < 256; i++)
                {
                    byte ch = _bus.Read8(ptr + (uint)i);
                    if (ch == 0) break;
                    sb.Append((char)ch);
                }
                if (sb.Length > 0) _bus.LogKernel($"EE: {sb}");
                cpu.GprLo[2] = (ulong)sb.Length;
                break;
            }

            case 0x91: // PCS5 HLE Custom: Read DualShock 2 pad state
            {
                cpu.GprLo[2] = (ulong)((uint)(_sif.Pad1Buttons) | ((uint)_sif.Pad1Lx << 16) | ((uint)_sif.Pad1Ly << 24));
                cpu.GprLo[3] = (ulong)((uint)_sif.Pad1Rx | ((uint)_sif.Pad1Ry << 8));
                break;
            }

            case 0x92: // PCS5 HLE Custom: Yield/Wait VSync frame
                cpu.FrameYieldRequested = true;
                cpu.GprLo[2] = 0;
                break;

            default:
                cpu.GprLo[2] = 0;
                break;
        }
    }

    private bool SwitchToNextReadyThread(R5900Cpu cpu)
    {
        foreach (var th in _threads.Values)
        {
            if (th.Id != _currentThreadId && th.Ready && !th.Sleeping && th.WaitingSemaId == 0 && th.Pc != 0)
            {
                if (_threads.TryGetValue(_currentThreadId, out var cur))
                {
                    cur.Pc = cpu.Pc + 4;
                    cur.Sp = cpu.GprLo[29];
                }
                _currentThreadId = th.Id;
                cpu.Pc = th.Pc;
                cpu.GprLo[29] = th.Sp;
                cpu.GprLo[28] = th.Gp;
                cpu.GprLo[4] = th.Arg;
                return true;
            }
        }
        return false;
    }

    public void OnDmacComplete(R5900Cpu cpu, int channel)
    {
        if (cpu.UseBiosExceptions) return;
        foreach (var h in _dmacHandlers.ToArray())
        {
            if (h.Enabled && h.Cause == channel)
            {
                cpu.ExecuteCallback(h.HandlerAddr, (ulong)channel, h.Arg);
            }
        }
    }

    public void OnVBlank(R5900Cpu cpu)
    {
        if (_vsyncFlagPtr != 0) _bus.Write32(_vsyncFlagPtr, 1);
        if (_vsyncFlagPtr2 != 0) _bus.Write32(_vsyncFlagPtr2, 1);
        _sifRpc.OnVBlank();

        if (!cpu.UseBiosExceptions)
        {
            foreach (var h in _intcHandlers.ToArray())
            {
                if (h.Enabled && (h.Cause == 2 || h.Cause == 3))
                {
                    cpu.ExecuteCallback(h.HandlerAddr, (ulong)h.Cause, h.Arg);
                }
            }
        }
    }
}
