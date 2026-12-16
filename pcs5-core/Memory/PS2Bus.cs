// language: C#, file: pcs5-core/Memory/PS2Bus.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Buffers.Binary;
using System.Text;
using PCS5.Core.Hardware;

namespace PCS5.Core.Memory;

public sealed class PS2Bus
{
    public const int RamSize = 32 * 1024 * 1024;
    public const int ScratchpadSize = 16 * 1024;
    public const int BiosSize = 4 * 1024 * 1024;
    public const int VuMemSize = 16 * 1024;

    public readonly byte[] Ram = new byte[RamSize];
    public readonly byte[] Scratchpad = new byte[ScratchpadSize];
    public readonly byte[] Bios = new byte[BiosSize];
    public readonly byte[] Vu0Code = new byte[4 * 1024];
    public readonly byte[] Vu0Data = new byte[4 * 1024];
    public readonly byte[] Vu1Code = new byte[VuMemSize];
    public readonly byte[] Vu1Data = new byte[VuMemSize];

    private readonly IntcAndTimers _intc;
    private readonly Dmac _dmac;
    private readonly VifUnit _vif0;
    private readonly VifUnit _vif1;
    private readonly Gif _gif;
    private readonly GsRenderer _gs;
    private readonly IopSifPad _sif;

    private readonly StringBuilder _consoleLine = new();
    private readonly List<string> _kernelLog = new();
    private readonly object _logLock = new();
    private ulong _gifFifoLo;
    private bool _gifFifoHasLo;
    private ulong _vif1FifoLo;
    private bool _vif1FifoHasLo;
    private uint _mchRicm;
    private uint _mchDrd = 0x1F;

    public bool HasBiosLoaded { get; private set; }

    public PS2Bus(IntcAndTimers intc, Dmac dmac, VifUnit vif0, VifUnit vif1, Gif gif, GsRenderer gs, IopSifPad sif)
    {
        _intc = intc;
        _dmac = dmac;
        _vif0 = vif0;
        _vif1 = vif1;
        _gif = gif;
        _gs = gs;
        _sif = sif;
    }

    public void Reset(bool keepBios = true)
    {
        Array.Clear(Ram);
        Array.Clear(Scratchpad);
        Array.Clear(Vu0Code);
        Array.Clear(Vu0Data);
        Array.Clear(Vu1Code);
        Array.Clear(Vu1Data);
        if (!keepBios)
        {
            Array.Clear(Bios);
            HasBiosLoaded = false;
        }
        _gifFifoLo = 0;
        _gifFifoHasLo = false;
        _vif1FifoLo = 0;
        _vif1FifoHasLo = false;
        _mchRicm = 0;
        _mchDrd = 0x1F;
        lock (_logLock)
        {
            _consoleLine.Clear();
            _kernelLog.Clear();
        }
    }

    public void LoadBios(byte[] data)
    {
        Array.Clear(Bios);
        int len = Math.Min(data.Length, BiosSize);
        Buffer.BlockCopy(data, 0, Bios, 0, len);
        HasBiosLoaded = len > 0;
    }

    public void LogKernel(string message)
    {
        lock (_logLock)
        {
            _kernelLog.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            if (_kernelLog.Count > 200) _kernelLog.RemoveAt(0);
        }
    }

    public string[] GetKernelLogSnapshot()
    {
        lock (_logLock) return _kernelLog.ToArray();
    }

    public static uint TranslateVirtualToPhysical(uint vaddr)
    {
        // Scratchpad direct mapping (0x70000000..0x70003FFF)
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
            return vaddr;
        // KSEG0 (0x80000000..0x9FFFFFFF) & KSEG1 (0xA0000000..0xBFFFFFFF)
        if (vaddr >= 0x80000000u && vaddr < 0xC0000000u)
            return vaddr & 0x1FFFFFFFu;
        // Uncached RAM (0x20000000..0x21FFFFFF) & UCAB RAM (0x30000000..0x31FFFFFF)
        if ((vaddr >= 0x20000000u && vaddr < 0x22000000u) || (vaddr >= 0x30000000u && vaddr < 0x32000000u))
            return vaddr & 0x01FFFFFFu;
        return vaddr & 0x1FFFFFFFu;
    }

    public (ulong lo, ulong hi) ReadDmaQword(uint addr)
    {
        // On PS2 DMAC, bit 31 = 1 (or 0x70000000) selects Scratchpad
        if ((addr & 0x80000000u) != 0 || (addr >= 0x70000000u && addr < 0x70004000u))
        {
            int off = (int)(addr & 0x3FF0u);
            ulong lo = BinaryPrimitives.ReadUInt64LittleEndian(Scratchpad.AsSpan(off, 8));
            ulong hi = BinaryPrimitives.ReadUInt64LittleEndian(Scratchpad.AsSpan(off + 8, 8));
            return (lo, hi);
        }

        uint phys = addr & 0x01FFFFF0u;
        if (phys + 16 <= RamSize)
        {
            ulong lo = BinaryPrimitives.ReadUInt64LittleEndian(Ram.AsSpan((int)phys, 8));
            ulong hi = BinaryPrimitives.ReadUInt64LittleEndian(Ram.AsSpan((int)phys + 8, 8));
            return (lo, hi);
        }
        return (0, 0);
    }

    public void WriteDmaQword(uint addr, ulong lo, ulong hi)
    {
        if ((addr & 0x80000000u) != 0 || (addr >= 0x70000000u && addr < 0x70004000u))
        {
            int off = (int)(addr & 0x3FF0u);
            BinaryPrimitives.WriteUInt64LittleEndian(Scratchpad.AsSpan(off, 8), lo);
            BinaryPrimitives.WriteUInt64LittleEndian(Scratchpad.AsSpan(off + 8, 8), hi);
            return;
        }
        uint phys = addr & 0x01FFFFF0u;
        if (phys + 16 <= RamSize)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(Ram.AsSpan((int)phys, 8), lo);
            BinaryPrimitives.WriteUInt64LittleEndian(Ram.AsSpan((int)phys + 8, 8), hi);
        }
    }

    public byte Read8(uint vaddr)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
            return Scratchpad[vaddr & 0x3FFF];

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys < RamSize) return Ram[phys];
        if (phys >= 0x1FC00000u && phys < 0x20000000u) return Bios[phys - 0x1FC00000u];
        if (phys >= 0x11000000u && phys < 0x11001000u) return Vu0Code[phys & 0xFFF];
        if (phys >= 0x11004000u && phys < 0x11005000u) return Vu0Data[phys & 0xFFF];
        if (phys >= 0x11008000u && phys < 0x1100C000u) return Vu1Code[phys & 0x3FFF];
        if (phys >= 0x1100C000u && phys < 0x11010000u) return Vu1Data[phys & 0x3FFF];
        return 0;
    }

    public ushort Read16(uint vaddr)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
            return BinaryPrimitives.ReadUInt16LittleEndian(Scratchpad.AsSpan((int)(vaddr & 0x3FFE), 2));

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 2 <= RamSize)
            return BinaryPrimitives.ReadUInt16LittleEndian(Ram.AsSpan((int)phys, 2));
        if (phys >= 0x1FC00000u && phys + 2 <= 0x20000000u)
            return BinaryPrimitives.ReadUInt16LittleEndian(Bios.AsSpan((int)(phys - 0x1FC00000u), 2));
        return (ushort)(Read8(vaddr) | (Read8(vaddr + 1) << 8));
    }

    public uint Read32(uint vaddr)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
            return BinaryPrimitives.ReadUInt32LittleEndian(Scratchpad.AsSpan((int)(vaddr & 0x3FFC), 4));

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 4 <= RamSize)
            return BinaryPrimitives.ReadUInt32LittleEndian(Ram.AsSpan((int)phys, 4));
        if (phys >= 0x1FC00000u && phys + 4 <= 0x20000000u)
            return BinaryPrimitives.ReadUInt32LittleEndian(Bios.AsSpan((int)(phys - 0x1FC00000u), 4));

        if (phys >= 0x10000000u && phys < 0x10010000u)
        {
            uint off = phys & 0xFFFF;
            if (off < 0x2000 || off is 0xF000 or 0xF010) return _intc.ReadRegister(phys);
            if (off >= 0x3800 && off < 0x3C00) return _vif0.ReadRegister(phys);
            if (off >= 0x3C00 && off < 0x4000) return _vif1.ReadRegister(phys);
            if (off >= 0x8000 && off < 0xF000) return _dmac.ReadRegister(phys);
            if (off >= 0xF200 && off <= 0xF260) return _sif.ReadSifRegister(phys);
            if (off == 0xF430) return _mchRicm;
            if (off == 0xF440) return _mchDrd;
            return 0;
        }

        if (phys >= 0x12000000u && phys < 0x12002000u)
            return (uint)_gs.ReadPrivileged(phys);

        if (phys >= 0x11000000u && phys < 0x11010000u)
        {
            if (phys < 0x11001000u) return BinaryPrimitives.ReadUInt32LittleEndian(Vu0Code.AsSpan((int)(phys & 0xFFC), 4));
            if (phys >= 0x11004000u && phys < 0x11005000u) return BinaryPrimitives.ReadUInt32LittleEndian(Vu0Data.AsSpan((int)(phys & 0xFFC), 4));
            if (phys >= 0x11008000u && phys < 0x1100C000u) return BinaryPrimitives.ReadUInt32LittleEndian(Vu1Code.AsSpan((int)(phys & 0x3FFC), 4));
            if (phys >= 0x1100C000u && phys < 0x11010000u) return BinaryPrimitives.ReadUInt32LittleEndian(Vu1Data.AsSpan((int)(phys & 0x3FFC), 4));
        }
        return 0;
    }

    public ulong Read64(uint vaddr)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
            return BinaryPrimitives.ReadUInt64LittleEndian(Scratchpad.AsSpan((int)(vaddr & 0x3FF8), 8));

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 8 <= RamSize)
            return BinaryPrimitives.ReadUInt64LittleEndian(Ram.AsSpan((int)phys, 8));
        if (phys >= 0x1FC00000u && phys + 8 <= 0x20000000u)
            return BinaryPrimitives.ReadUInt64LittleEndian(Bios.AsSpan((int)(phys - 0x1FC00000u), 8));
        if (phys >= 0x12000000u && phys < 0x12002000u)
            return _gs.ReadPrivileged(phys);

        ulong lo = Read32(vaddr);
        ulong hi = Read32(vaddr + 4);
        return lo | (hi << 32);
    }

    public void Write8(uint vaddr, byte value)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
        {
            Scratchpad[vaddr & 0x3FFF] = value;
            return;
        }
        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys < RamSize) { Ram[phys] = value; return; }
        if (phys == 0x1000F180u) AppendConsoleChar((char)value);
    }

    public void Write16(uint vaddr, ushort value)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(Scratchpad.AsSpan((int)(vaddr & 0x3FFE), 2), value);
            return;
        }
        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 2 <= RamSize)
            BinaryPrimitives.WriteUInt16LittleEndian(Ram.AsSpan((int)phys, 2), value);
    }

    public void Write32(uint vaddr, uint value)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(Scratchpad.AsSpan((int)(vaddr & 0x3FFC), 4), value);
            return;
        }

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 4 <= RamSize)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(Ram.AsSpan((int)phys, 4), value);
            return;
        }

        if (phys >= 0x10000000u && phys < 0x10010000u)
        {
            uint off = phys & 0xFFFF;
            if (off < 0x2000 || off is 0xF000 or 0xF010) { _intc.WriteRegister(phys, value); return; }
            if (off >= 0x3800 && off < 0x3C00) { _vif0.WriteRegister(phys, value); return; }
            if (off >= 0x3C00 && off < 0x4000) { _vif1.WriteRegister(phys, value); return; }
            if (off >= 0x4000 && off < 0x4010) { _vif0.WriteWord(value); return; }
            if (off >= 0x5000 && off < 0x5010) { _vif1.WriteWord(value); return; }
            if (off >= 0x8000 && off < 0xF000) { _dmac.WriteRegister(phys, value); return; }
            if (off >= 0xF200 && off <= 0xF260) { _sif.WriteSifRegister(phys, value); return; }
            if (off == 0xF180) { AppendConsoleChar((char)(value & 0xFF)); return; }
            if (off == 0xF430) { _mchRicm = value & 0x7FFFFFFFu; return; }
            if (off == 0xF440) { _mchDrd = value; return; }
            return;
        }

        if (phys >= 0x12000000u && phys < 0x12002000u)
        {
            _gs.WritePrivileged(phys, value);
            return;
        }

        if (phys >= 0x11000000u && phys < 0x11010000u)
        {
            if (phys < 0x11001000u) BinaryPrimitives.WriteUInt32LittleEndian(Vu0Code.AsSpan((int)(phys & 0xFFC), 4), value);
            else if (phys >= 0x11004000u && phys < 0x11005000u) BinaryPrimitives.WriteUInt32LittleEndian(Vu0Data.AsSpan((int)(phys & 0xFFC), 4), value);
            else if (phys >= 0x11008000u && phys < 0x1100C000u) BinaryPrimitives.WriteUInt32LittleEndian(Vu1Code.AsSpan((int)(phys & 0x3FFC), 4), value);
            else if (phys >= 0x1100C000u && phys < 0x11010000u) BinaryPrimitives.WriteUInt32LittleEndian(Vu1Data.AsSpan((int)(phys & 0x3FFC), 4), value);
        }
    }

    public void Write64(uint vaddr, ulong value)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(Scratchpad.AsSpan((int)(vaddr & 0x3FF8), 8), value);
            return;
        }

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 8 <= RamSize)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(Ram.AsSpan((int)phys, 8), value);
            return;
        }

        if (phys >= 0x12000000u && phys < 0x12002000u)
        {
            _gs.WritePrivileged(phys, value);
            return;
        }

        if (phys >= 0x10006000u && phys < 0x10006010u)
        {
            if (!_gifFifoHasLo) { _gifFifoLo = value; _gifFifoHasLo = true; }
            else { _gif.WriteQword(_gifFifoLo, value); _gifFifoHasLo = false; }
            return;
        }

        if (phys >= 0x10005000u && phys < 0x10005010u)
        {
            if (!_vif1FifoHasLo) { _vif1FifoLo = value; _vif1FifoHasLo = true; }
            else { _vif1.WriteQword(_vif1FifoLo, value); _vif1FifoHasLo = false; }
            return;
        }

        Write32(vaddr, (uint)(value & 0xFFFFFFFF));
        Write32(vaddr + 4, (uint)(value >> 32));
    }

    public void Write128(uint vaddr, ulong lo, ulong hi)
    {
        if (vaddr >= 0x70000000u && vaddr < 0x70004000u)
        {
            int off = (int)(vaddr & 0x3FF0);
            BinaryPrimitives.WriteUInt64LittleEndian(Scratchpad.AsSpan(off, 8), lo);
            BinaryPrimitives.WriteUInt64LittleEndian(Scratchpad.AsSpan(off + 8, 8), hi);
            return;
        }

        uint phys = TranslateVirtualToPhysical(vaddr);
        if (phys + 16 <= RamSize)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(Ram.AsSpan((int)phys, 8), lo);
            BinaryPrimitives.WriteUInt64LittleEndian(Ram.AsSpan((int)phys + 8, 8), hi);
            return;
        }

        if (phys >= 0x10006000u && phys < 0x10006010u)
        {
            _gif.WriteQword(lo, hi);
            return;
        }

        if (phys >= 0x10005000u && phys < 0x10005010u)
        {
            _vif1.WriteQword(lo, hi);
            return;
        }

        if (phys >= 0x10004000u && phys < 0x10004010u)
        {
            _vif0.WriteQword(lo, hi);
            return;
        }

        Write64(vaddr, lo);
        Write64(vaddr + 8, hi);
    }

    private void AppendConsoleChar(char ch)
    {
        if (ch == '\r') return;
        lock (_logLock)
        {
            if (ch == '\n')
            {
                if (_consoleLine.Length > 0)
                {
                    LogKernel($"EE: {_consoleLine}");
                    _consoleLine.Clear();
                }
            }
            else if (ch >= 32 && ch < 127)
            {
                _consoleLine.Append(ch);
            }
        }
    }
}
