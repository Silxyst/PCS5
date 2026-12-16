// language: C#, file: pcs5-core/Hardware/IntcAndTimers.cs, target: PCS5 Clean-Room PS2 Emulator
namespace PCS5.Core.Hardware;

public sealed class IntcAndTimers
{
    public const uint INTC_VBLANK_START = 1u << 2;
    public const uint INTC_VBLANK_END = 1u << 3;
    public const uint INTC_VIF0 = 1u << 4;
    public const uint INTC_VIF1 = 1u << 5;
    public const uint INTC_VU0 = 1u << 6;
    public const uint INTC_VU1 = 1u << 7;
    public const uint INTC_TIMER0 = 1u << 9;
    public const uint INTC_TIMER1 = 1u << 10;
    public const uint INTC_TIMER2 = 1u << 11;
    public const uint INTC_TIMER3 = 1u << 12;

    public uint IStat;
    public uint IMask;

    public readonly uint[] TimerCount = new uint[4];
    public readonly uint[] TimerMode = new uint[4];
    public readonly uint[] TimerComp = new uint[4];
    public readonly uint[] TimerHold = new uint[4];
    private readonly uint[] _prescaleAccum = new uint[4];

    public bool HasPendingInterrupt => (IStat & IMask) != 0;

    public void Reset()
    {
        IStat = 0;
        IMask = 0;
        Array.Clear(TimerCount);
        Array.Clear(TimerMode);
        Array.Clear(TimerComp);
        Array.Clear(TimerHold);
        Array.Clear(_prescaleAccum);
    }

    public void Raise(uint irqMask)
    {
        IStat |= irqMask;
    }

    public void WriteStat(uint value)
    {
        // Writing 1 clears the corresponding interrupt bit on EE INTC
        IStat &= ~value;
    }

    public void WriteMask(uint value)
    {
        // Writing 1 toggles the mask bit on EE INTC
        IMask ^= value;
    }

    public uint ReadRegister(uint physAddr)
    {
        uint offset = physAddr & 0xFFFF;
        if (offset == 0xF000) return IStat;
        if (offset == 0xF010) return IMask;

        int timerIdx = offset switch
        {
            >= 0x0000 and < 0x0800 => 0,
            >= 0x0800 and < 0x1000 => 1,
            >= 0x1000 and < 0x1800 => 2,
            >= 0x1800 and < 0x2000 => 3,
            _ => -1,
        };
        if (timerIdx >= 0)
        {
            return (offset & 0xFF) switch
            {
                0x00 => TimerCount[timerIdx],
                0x10 => TimerMode[timerIdx],
                0x20 => TimerComp[timerIdx],
                0x30 => TimerHold[timerIdx],
                _ => 0,
            };
        }

        return 0;
    }

    public void WriteRegister(uint physAddr, uint value)
    {
        uint offset = physAddr & 0xFFFF;
        if (offset == 0xF000) { WriteStat(value); return; }
        if (offset == 0xF010) { WriteMask(value); return; }

        int timerIdx = offset switch
        {
            >= 0x0000 and < 0x0800 => 0,
            >= 0x0800 and < 0x1000 => 1,
            >= 0x1000 and < 0x1800 => 2,
            >= 0x1800 and < 0x2000 => 3,
            _ => -1,
        };
        if (timerIdx >= 0)
        {
            switch (offset & 0xFF)
            {
                case 0x00: TimerCount[timerIdx] = value & 0xFFFF; break;
                case 0x10:
                    // Writing 1 to bits 10/11 clears Equal/Overflow flags
                    uint clearFlags = value & 0x0C00;
                    TimerMode[timerIdx] = (TimerMode[timerIdx] & clearFlags) == clearFlags
                        ? (value & ~0x0C00u)
                        : (value & ~clearFlags) | (TimerMode[timerIdx] & ~clearFlags & 0x0C00u);
                    break;
                case 0x20: TimerComp[timerIdx] = value & 0xFFFF; break;
                case 0x30: TimerHold[timerIdx] = value & 0xFFFF; break;
            }
        }
    }

    public void StepBusCycles(uint busCycles)
    {
        for (int i = 0; i < 4; i++)
        {
            uint mode = TimerMode[i];
            if ((mode & (1u << 7)) == 0) continue; // CUE = Count Enable

            uint clks = mode & 0x3;
            uint div = clks switch
            {
                0 => 1,
                1 => 16,
                2 => 256,
                _ => 9370, // HBlank approximation
            };

            _prescaleAccum[i] += busCycles;
            uint ticks = _prescaleAccum[i] / div;
            if (ticks == 0) continue;
            _prescaleAccum[i] %= div;

            uint prev = TimerCount[i] & 0xFFFF;
            uint next = prev + ticks;
            uint comp = TimerComp[i] & 0xFFFF;

            if (comp > 0 && prev < comp && next >= comp)
            {
                TimerMode[i] |= 1u << 10; // EquF
                if ((mode & (1u << 8)) != 0) Raise(INTC_TIMER0 << i); // CMPE
                if ((mode & (1u << 6)) != 0) next = 0; // ZRET
            }

            if (next >= 0x10000)
            {
                TimerMode[i] |= 1u << 11; // OvfF
                if ((mode & (1u << 9)) != 0) Raise(INTC_TIMER0 << i); // OVFE
                next &= 0xFFFF;
            }

            TimerCount[i] = next;
        }
    }
}
