// language: C#, file: pcs5-core/Hardware/Dmac.cs, target: PCS5 Clean-Room PS2 Emulator
using PCS5.Core.Memory;

namespace PCS5.Core.Hardware;

public sealed class Dmac
{
    public struct DmaChannel
    {
        public uint Chcr;
        public uint Madr;
        public uint Qwc;
        public uint Tadr;
        public uint Asr0;
        public uint Asr1;
        public uint Sadr;
    }

    // Channel indices: 0=VIF0, 1=VIF1, 2=GIF, 3=fromIPU, 4=toIPU, 5=SIF0, 6=SIF1, 7=SIF2, 8=fromSPR, 9=toSPR
    public readonly DmaChannel[] Channels = new DmaChannel[10];
    public uint DmaCtrl;
    public uint DmaStat;
    public uint DmaPcr;
    public uint DmaSqwc;
    public uint DmaRbsr;
    public uint DmaRbor;

    private readonly VifUnit _vif0;
    private readonly VifUnit _vif1;
    private readonly Gif _gif;
    private readonly IntcAndTimers _intc;
    private readonly SifRpcHle _sifRpc;
    private PS2Bus? _bus;

    public Action<int>? OnDmaComplete;
    public long TotalDmaQwords { get; private set; }
    public bool HasPendingInterrupt => ((DmaStat & 0xFFFF) & ((DmaStat >> 16) & 0xFFFF)) != 0;

    public Dmac(VifUnit vif0, VifUnit vif1, Gif gif, IntcAndTimers intc, SifRpcHle sifRpc)
    {
        _vif0 = vif0;
        _vif1 = vif1;
        _gif = gif;
        _intc = intc;
        _sifRpc = sifRpc;
    }

    public void AttachBus(PS2Bus bus) => _bus = bus;

    public void Reset()
    {
        Array.Clear(Channels);
        DmaCtrl = 0;
        DmaStat = 0;
        DmaPcr = 0;
        DmaSqwc = 0;
        DmaRbsr = 0;
        DmaRbor = 0;
        TotalDmaQwords = 0;
    }

    private static int MapChannelIndex(uint physAddr)
    {
        uint hi = physAddr & 0xFF00;
        return hi switch
        {
            0x8000 => 0,
            0x9000 => 1,
            0xA000 => 2,
            0xB000 => 3,
            0xB400 => 4,
            0xC000 => 5,
            0xC400 => 6,
            0xC800 => 7,
            0xD000 => 8,
            0xD400 => 9,
            _ => -1,
        };
    }

    public uint ReadRegister(uint physAddr)
    {
        if ((physAddr & 0xFFFF) >= 0xE000)
        {
            return (physAddr & 0xFF) switch
            {
                0x00 => DmaCtrl,
                0x10 => DmaStat,
                0x20 => DmaPcr,
                0x30 => DmaSqwc,
                0x40 => DmaRbsr,
                0x50 => DmaRbor,
                _ => 0,
            };
        }

        int ch = MapChannelIndex(physAddr);
        if (ch < 0) return 0;
        return (physAddr & 0xFF) switch
        {
            0x00 => Channels[ch].Chcr,
            0x10 => Channels[ch].Madr,
            0x20 => Channels[ch].Qwc,
            0x30 => Channels[ch].Tadr,
            0x40 => Channels[ch].Asr0,
            0x50 => Channels[ch].Asr1,
            0x80 => Channels[ch].Sadr,
            _ => 0,
        };
    }

    public void WriteRegister(uint physAddr, uint value)
    {
        if ((physAddr & 0xFFFF) >= 0xE000)
        {
            switch (physAddr & 0xFF)
            {
                case 0x00: DmaCtrl = value; break;
                case 0x10:
                    uint statClear = value & 0xFFFF;
                    uint maskToggle = value & 0xFFFF0000;
                    DmaStat = (DmaStat & ~statClear) ^ maskToggle;
                    break;
                case 0x20: DmaPcr = value; break;
                case 0x30: DmaSqwc = value; break;
                case 0x40: DmaRbsr = value; break;
                case 0x50: DmaRbor = value; break;
            }
            return;
        }

        int ch = MapChannelIndex(physAddr);
        if (ch < 0) return;

        switch (physAddr & 0xFF)
        {
            case 0x00:
                Channels[ch].Chcr = value;
                if ((value & (1u << 8)) != 0) // STR = Start DMA
                {
                    ExecuteChannel(ch);
                }
                break;
            case 0x10: Channels[ch].Madr = value; break;
            case 0x20: Channels[ch].Qwc = value & 0xFFFF; break;
            case 0x30: Channels[ch].Tadr = value; break;
            case 0x40: Channels[ch].Asr0 = value; break;
            case 0x50: Channels[ch].Asr1 = value; break;
            case 0x80: Channels[ch].Sadr = value & 0x3FF0; break;
        }
    }

    private void ExecuteChannel(int ch)
    {
        if (_bus == null) return;
        ref DmaChannel c = ref Channels[ch];
        uint mode = (c.Chcr >> 2) & 0x3; // 0=Normal, 1=Chain, 2=Interleave

        if (ch == 8) // fromSPR (Scratchpad -> Main RAM)
        {
            uint qwc = c.Qwc;
            uint dst = c.Madr;
            uint spr = 0x70000000u | (c.Sadr & 0x3FF0u);
            for (uint i = 0; i < qwc; i++)
            {
                var (lo, hi) = _bus.ReadDmaQword(spr);
                _bus.WriteDmaQword(dst, lo, hi);
                spr += 16;
                dst += 16;
                TotalDmaQwords++;
            }
            c.Madr = dst;
            c.Qwc = 0;
        }
        else if (ch == 9) // toSPR (Main RAM -> Scratchpad)
        {
            uint qwc = c.Qwc;
            uint src = c.Madr;
            uint spr = 0x70000000u | (c.Sadr & 0x3FF0u);
            for (uint i = 0; i < qwc; i++)
            {
                var (lo, hi) = _bus.ReadDmaQword(src);
                _bus.WriteDmaQword(spr, lo, hi);
                src += 16;
                spr += 16;
                TotalDmaQwords++;
            }
            c.Madr = src;
            c.Qwc = 0;
        }
        else if (ch == 6 && mode == 1) // SIF1 (EE -> IOP RPC)
        {
            bool done = false;
            int safety = 0;
            while (!done && safety++ < 4096)
            {
                var (tagLo, _) = _bus.ReadDmaQword(c.Tadr);
                uint qwc = (uint)(tagLo & 0xFFFF);
                uint id = (uint)((tagLo >> 28) & 0x7);
                uint addrField = (uint)(tagLo >> 32) & 0xFFFFFFF0;
                uint srcAddr = id is 0 or 3 or 4 ? addrField : c.Tadr + 16;
                if (qwc > 0) _sifRpc.ProcessSif1Packet(srcAddr, qwc * 16);
                TotalDmaQwords += qwc;
                c.Tadr = id == 2 ? addrField : c.Tadr + 16 + (id is 1 or 7 ? qwc * 16 : 0);
                if (id is 0 or 7) done = true;
            }
            c.Qwc = 0;
        }
        else if (mode == 0)
        {
            uint qwc = c.Qwc;
            uint addr = c.Madr;
            for (uint i = 0; i < qwc; i++)
            {
                var (lo, hi) = _bus.ReadDmaQword(addr);
                DispatchChannelQword(ch, lo, hi);
                addr += 16;
                TotalDmaQwords++;
            }
            c.Madr = addr;
            c.Qwc = 0;
        }
        else if (mode == 1) // Source Chain Mode
        {
            bool done = false;
            int safety = 0;
            uint[] callStack = new uint[2];
            int asp = 0;
            bool tte = ((c.Chcr >> 6) & 1) != 0;

            while (!done && safety++ < 65536)
            {
                var (tagLo, tagHi) = _bus.ReadDmaQword(c.Tadr);
                uint qwc = (uint)(tagLo & 0xFFFF);
                uint id = (uint)((tagLo >> 28) & 0x7);
                bool irq = ((tagLo >> 31) & 1) != 0;
                uint addrField = (uint)(tagLo >> 32);

                if (tte)
                {
                    if (ch == 0) { _vif0.WriteWord((uint)(tagHi & 0xFFFFFFFF)); _vif0.WriteWord((uint)(tagHi >> 32)); }
                    else if (ch == 1) { _vif1.WriteWord((uint)(tagHi & 0xFFFFFFFF)); _vif1.WriteWord((uint)(tagHi >> 32)); }
                    else DispatchChannelQword(ch, tagHi, 0);
                }

                uint srcAddr = c.Madr;
                uint nextTadr = c.Tadr + 16;

                switch (id)
                {
                    case 0: srcAddr = addrField; done = true; break; // REFE
                    case 1: srcAddr = c.Tadr + 16; nextTadr = srcAddr + qwc * 16; break; // CNT
                    case 2: srcAddr = c.Tadr + 16; nextTadr = addrField; break; // NEXT
                    case 3: case 4: srcAddr = addrField; nextTadr = c.Tadr + 16; break; // REF / REFS
                    case 5: // CALL
                        srcAddr = c.Tadr + 16;
                        if (asp < 2) callStack[asp++] = srcAddr + qwc * 16;
                        nextTadr = addrField;
                        break;
                    case 6: // RET
                        srcAddr = c.Tadr + 16;
                        if (asp > 0) nextTadr = callStack[--asp];
                        else done = true;
                        break;
                    case 7: srcAddr = c.Tadr + 16; done = true; break; // END
                }

                for (uint i = 0; i < qwc; i++)
                {
                    var (lo, hi) = _bus.ReadDmaQword(srcAddr);
                    DispatchChannelQword(ch, lo, hi);
                    srcAddr += 16;
                    TotalDmaQwords++;
                }

                c.Madr = srcAddr;
                c.Tadr = nextTadr;
                c.Qwc = 0;
                if (irq && ((c.Chcr >> 7) & 1) != 0) done = true;
            }
        }

        c.Chcr &= ~(1u << 8); // Clear STR
        DmaStat |= 1u << ch;
        OnDmaComplete?.Invoke(ch);
    }

    private void DispatchChannelQword(int ch, ulong lo, ulong hi)
    {
        switch (ch)
        {
            case 0: _vif0.WriteQword(lo, hi); break;
            case 1: _vif1.WriteQword(lo, hi); break;
            case 2: _gif.WriteQword(lo, hi); break;
        }
    }
}
