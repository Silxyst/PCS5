// language: C#, file: pcs5-core/Cpu/R5900Cop0.cs, target: PCS5 Clean-Room PS2 Emulator
namespace PCS5.Core.Cpu;

public sealed class R5900Cop0
{
    public readonly uint[] Regs = new uint[32];

    public const int Index = 0;
    public const int Random = 1;
    public const int EntryLo0 = 2;
    public const int EntryLo1 = 3;
    public const int Context = 4;
    public const int PageMask = 5;
    public const int Wired = 6;
    public const int BadVAddr = 8;
    public const int Count = 9;
    public const int EntryHi = 10;
    public const int Compare = 11;
    public const int Status = 12;
    public const int Cause = 13;
    public const int EPC = 14;
    public const int PRId = 15;
    public const int Config = 16;
    public const int ErrorEPC = 30;

    public void Reset()
    {
        Array.Clear(Regs);
        Regs[PRId] = 0x00002E20; // Sony EE R5900 revision 2.0
        Regs[Status] = 0x00400004; // BEV=1, ERL=1
        Regs[Config] = 0x0000440;
        Regs[Random] = 47;
    }

    public bool InterruptsEnabled => (Regs[Status] & 0x1) != 0 && (Regs[Status] & 0x6) == 0 && (Regs[Status] & (1u << 16)) != 0;
}
