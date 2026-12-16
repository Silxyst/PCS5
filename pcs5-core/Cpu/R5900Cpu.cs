// language: C#, file: pcs5-core/Cpu/R5900Cpu.cs, target: PCS5 Clean-Room PS2 Emulator
using PCS5.Core.Hardware;
using PCS5.Core.Kernel;
using PCS5.Core.Memory;

namespace PCS5.Core.Cpu;

public sealed class R5900Cpu
{
    public readonly ulong[] GprLo = new ulong[32];
    public readonly ulong[] GprHi = new ulong[32];
    public readonly float[] Fpr = new float[32];
    public float FpuAcc;
    public uint Fcr31;
    public ulong Hi, Lo, Hi1, Lo1;
    public uint Pc;
    public uint Sa;

    public readonly R5900Cop0 Cop0 = new();
    private readonly PS2Bus _bus;
    private readonly HleKernel _kernel;
    private readonly VuUnits _vu;
    private readonly IntcAndTimers _intc;
    private readonly Dmac _dmac;

    private bool _inDelaySlot;
    private bool _branchPending;
    private uint _branchTarget;
    private bool _pcOverridden;
    private bool _nullifyDelaySlot;

    public bool UseBiosExceptions { get; set; }
    public bool FrameYieldRequested { get; set; }
    public long TotalInstructions { get; set; }
    public long TotalCycles { get; set; }
    public long UnhandledOpcodeCount { get; private set; }

    public R5900Cpu(PS2Bus bus, HleKernel kernel, VuUnits vu, IntcAndTimers intc, Dmac dmac)
    {
        _bus = bus;
        _kernel = kernel;
        _vu = vu;
        _intc = intc;
        _dmac = dmac;
    }

    public void Reset(uint entryPc = 0xBFC00000u)
    {
        Array.Clear(GprLo);
        Array.Clear(GprHi);
        Array.Clear(Fpr);
        FpuAcc = 0f;
        Fcr31 = 0;
        Hi = Lo = Hi1 = Lo1 = 0;
        Sa = 0;
        Pc = entryPc;
        _inDelaySlot = false;
        _branchPending = false;
        _branchTarget = 0;
        _pcOverridden = false;
        _nullifyDelaySlot = false;
        FrameYieldRequested = false;
        TotalInstructions = 0;
        TotalCycles = 0;
        UnhandledOpcodeCount = 0;
        Cop0.Reset();
        GprLo[29] = 0x01FF0000UL; // $sp
        GprLo[28] = 0x01000000UL; // $gp
    }

    public void Step()
    {
        if (UseBiosExceptions && Cop0.InterruptsEnabled && (_intc.HasPendingInterrupt || _dmac.HasPendingInterrupt))
        {
            TriggerException(0, Pc);
            return;
        }

        uint currentPc = Pc;
        uint instr = _bus.Read32(currentPc);
        TotalInstructions++;
        TotalCycles += 2;
        Cop0.Regs[R5900Cop0.Count] += 2;

        bool wasDelaySlot = _inDelaySlot;
        uint nextPc = currentPc + 4;
        if (wasDelaySlot)
        {
            nextPc = _branchTarget;
            _inDelaySlot = false;
            _branchPending = false;
        }

        _pcOverridden = false;
        _nullifyDelaySlot = false;

        ExecuteInstruction(instr, currentPc);

        if (!_pcOverridden)
        {
            if (_nullifyDelaySlot)
            {
                _branchPending = false;
                _inDelaySlot = false;
                Pc = currentPc + 8;
            }
            else if (_branchPending && !wasDelaySlot)
            {
                _inDelaySlot = true;
                Pc = currentPc + 4;
            }
            else
            {
                Pc = nextPc;
            }
        }

        GprLo[0] = 0;
        GprHi[0] = 0;
    }

    public void ExecuteCallback(uint funcAddr, ulong a0, ulong a1, int maxSteps = 16384)
    {
        if (funcAddr == 0) return;

        uint savedPc = Pc;
        bool savedDelay = _inDelaySlot;
        bool savedBranch = _branchPending;
        uint savedTarget = _branchTarget;
        ulong savedRa = GprLo[31];
        ulong savedA0 = GprLo[4];
        ulong savedA1 = GprLo[5];
        ulong savedV0 = GprLo[2];
        ulong savedV1 = GprLo[3];

        const uint SentinelRa = 0xFFFFDEADu;
        Pc = funcAddr;
        _inDelaySlot = false;
        _branchPending = false;
        GprLo[31] = SentinelRa;
        GprLo[4] = a0;
        GprLo[5] = a1;

        for (int i = 0; i < maxSteps && Pc != SentinelRa && !_kernel.Exited; i++)
        {
            Step();
        }

        Pc = savedPc;
        _inDelaySlot = savedDelay;
        _branchPending = savedBranch;
        _branchTarget = savedTarget;
        GprLo[31] = savedRa;
        GprLo[4] = savedA0;
        GprLo[5] = savedA1;
        GprLo[2] = savedV0;
        GprLo[3] = savedV1;
    }

    private void ScheduleBranch(uint target)
    {
        _branchPending = true;
        _branchTarget = target;
    }

    private void TriggerException(uint excCode, uint currentPc)
    {
        Cop0.Regs[R5900Cop0.Cause] = (Cop0.Regs[R5900Cop0.Cause] & ~0x7Cu) | ((excCode & 0x1F) << 2);
        Cop0.Regs[R5900Cop0.EPC] = _inDelaySlot ? currentPc - 4 : currentPc;
        Cop0.Regs[R5900Cop0.Status] |= 0x2; // EXL = 1
        _inDelaySlot = false;
        _branchPending = false;
        _pcOverridden = true;
        bool bev = (Cop0.Regs[R5900Cop0.Status] & (1u << 22)) != 0;
        Pc = bev ? 0xBFC00380u : 0x80000180u;
    }

    private void ExecuteInstruction(uint instr, uint pc)
    {
        if (instr == 0) return; // NOP

        uint op = instr >> 26;
        int rs = (int)((instr >> 21) & 0x1F);
        int rt = (int)((instr >> 16) & 0x1F);
        int rd = (int)((instr >> 11) & 0x1F);
        int shamt = (int)((instr >> 6) & 0x1F);
        uint funct = instr & 0x3F;
        ushort imm = (ushort)(instr & 0xFFFF);
        int simm = (short)imm;
        uint branchTarget = pc + 4 + (uint)(simm << 2);

        switch (op)
        {
            case 0x00: ExecuteSpecial(instr, pc, rs, rt, rd, shamt, funct); break;
            case 0x01: ExecuteRegimm(pc, rs, rt, branchTarget); break;
            case 0x02: ScheduleBranch(((pc + 4) & 0xF0000000u) | ((instr & 0x03FFFFFFu) << 2)); break; // J
            case 0x03: // JAL
                GprLo[31] = (ulong)(long)(int)(pc + 8);
                ScheduleBranch(((pc + 4) & 0xF0000000u) | ((instr & 0x03FFFFFFu) << 2));
                break;
            case 0x04: if (GprLo[rs] == GprLo[rt]) ScheduleBranch(branchTarget); break; // BEQ
            case 0x05: if (GprLo[rs] != GprLo[rt]) ScheduleBranch(branchTarget); break; // BNE
            case 0x06: if ((long)GprLo[rs] <= 0) ScheduleBranch(branchTarget); break; // BLEZ
            case 0x07: if ((long)GprLo[rs] > 0) ScheduleBranch(branchTarget); break; // BGTZ
            case 0x08: case 0x09: GprLo[rt] = (ulong)(long)((int)GprLo[rs] + simm); break; // ADDI / ADDIU
            case 0x0A: GprLo[rt] = (long)GprLo[rs] < simm ? 1UL : 0UL; break; // SLTI
            case 0x0B: GprLo[rt] = GprLo[rs] < (ulong)(long)simm ? 1UL : 0UL; break; // SLTIU
            case 0x0C: GprLo[rt] = GprLo[rs] & imm; break; // ANDI
            case 0x0D: GprLo[rt] = GprLo[rs] | imm; break; // ORI
            case 0x0E: GprLo[rt] = GprLo[rs] ^ imm; break; // XORI
            case 0x0F: GprLo[rt] = (ulong)(long)(simm << 16); break; // LUI
            case 0x10: ExecuteCop0(instr, branchTarget, rs, rt, rd); break;
            case 0x11: ExecuteCop1(instr, branchTarget, rs, rt, rd, shamt, funct); break;
            case 0x12: ExecuteCop2(instr, rs, rt, rd); break;
            case 0x14: if (GprLo[rs] == GprLo[rt]) ScheduleBranch(branchTarget); else _nullifyDelaySlot = true; break; // BEQL
            case 0x15: if (GprLo[rs] != GprLo[rt]) ScheduleBranch(branchTarget); else _nullifyDelaySlot = true; break; // BNEL
            case 0x16: if ((long)GprLo[rs] <= 0) ScheduleBranch(branchTarget); else _nullifyDelaySlot = true; break; // BLEZL
            case 0x17: if ((long)GprLo[rs] > 0) ScheduleBranch(branchTarget); else _nullifyDelaySlot = true; break; // BGTZL
            case 0x18: case 0x19: GprLo[rt] = GprLo[rs] + (ulong)(long)simm; break; // DADDI / DADDIU
            case 0x1A: LoadDwordLeft(rs, rt, simm); break;  // LDL
            case 0x1B: LoadDwordRight(rs, rt, simm); break; // LDR
            case 0x1C: ExecuteMmi(instr, rs, rt, rd, shamt, funct); break;
            case 0x1E: // LQ
            {
                uint addr = (uint)((int)GprLo[rs] + simm) & ~0xFu;
                GprLo[rt] = _bus.Read64(addr);
                GprHi[rt] = _bus.Read64(addr + 8);
                break;
            }
            case 0x1F: // SQ
            {
                uint addr = (uint)((int)GprLo[rs] + simm) & ~0xFu;
                _bus.Write128(addr, GprLo[rt], GprHi[rt]);
                break;
            }
            case 0x20: GprLo[rt] = (ulong)(long)(sbyte)_bus.Read8((uint)((int)GprLo[rs] + simm)); break; // LB
            case 0x21: GprLo[rt] = (ulong)(long)(short)_bus.Read16((uint)((int)GprLo[rs] + simm)); break; // LH
            case 0x22: LoadWordLeft(rs, rt, simm); break; // LWL
            case 0x23: GprLo[rt] = (ulong)(long)(int)_bus.Read32((uint)((int)GprLo[rs] + simm)); break; // LW
            case 0x24: GprLo[rt] = _bus.Read8((uint)((int)GprLo[rs] + simm)); break; // LBU
            case 0x25: GprLo[rt] = _bus.Read16((uint)((int)GprLo[rs] + simm)); break; // LHU
            case 0x26: LoadWordRight(rs, rt, simm); break; // LWR
            case 0x27: GprLo[rt] = _bus.Read32((uint)((int)GprLo[rs] + simm)); break; // LWU
            case 0x28: _bus.Write8((uint)((int)GprLo[rs] + simm), (byte)(GprLo[rt] & 0xFF)); break; // SB
            case 0x29: _bus.Write16((uint)((int)GprLo[rs] + simm), (ushort)(GprLo[rt] & 0xFFFF)); break; // SH
            case 0x2A: StoreWordLeft(rs, rt, simm); break; // SWL
            case 0x2B: _bus.Write32((uint)((int)GprLo[rs] + simm), (uint)(GprLo[rt] & 0xFFFFFFFF)); break; // SW
            case 0x2C: StoreDwordLeft(rs, rt, simm); break; // SDL
            case 0x2D: StoreDwordRight(rs, rt, simm); break; // SDR
            case 0x2E: StoreWordRight(rs, rt, simm); break; // SWR
            case 0x2F: break; // CACHE
            case 0x31: Fpr[rt] = BitConverter.UInt32BitsToSingle(_bus.Read32((uint)((int)GprLo[rs] + simm))); break; // LWC1
            case 0x33: break; // PREF
            case 0x36: // LQC2
            {
                uint addr = (uint)((int)GprLo[rs] + simm) & ~0xFu;
                _vu.Vf[rt] = new Vec128
                {
                    X = BitConverter.UInt32BitsToSingle(_bus.Read32(addr)),
                    Y = BitConverter.UInt32BitsToSingle(_bus.Read32(addr + 4)),
                    Z = BitConverter.UInt32BitsToSingle(_bus.Read32(addr + 8)),
                    W = BitConverter.UInt32BitsToSingle(_bus.Read32(addr + 12)),
                };
                break;
            }
            case 0x37: GprLo[rt] = _bus.Read64((uint)((int)GprLo[rs] + simm)); break; // LD
            case 0x39: _bus.Write32((uint)((int)GprLo[rs] + simm), BitConverter.SingleToUInt32Bits(Fpr[rt])); break; // SWC1
            case 0x3E: // SQC2
            {
                uint addr = (uint)((int)GprLo[rs] + simm) & ~0xFu;
                Vec128 v = _vu.Vf[rt];
                _bus.Write32(addr, BitConverter.SingleToUInt32Bits(v.X));
                _bus.Write32(addr + 4, BitConverter.SingleToUInt32Bits(v.Y));
                _bus.Write32(addr + 8, BitConverter.SingleToUInt32Bits(v.Z));
                _bus.Write32(addr + 12, BitConverter.SingleToUInt32Bits(v.W));
                break;
            }
            case 0x3F: _bus.Write64((uint)((int)GprLo[rs] + simm), GprLo[rt]); break; // SD
            default:
                UnhandledOpcodeCount++;
                break;
        }
    }

    private void LoadWordLeft(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        uint mem = _bus.Read32(addr & ~3u);
        int shift = (int)(addr & 3u);
        uint cur = (uint)GprLo[rt];
        uint val = shift switch
        {
            0 => (cur & 0x00FFFFFFu) | (mem << 24),
            1 => (cur & 0x0000FFFFu) | (mem << 16),
            2 => (cur & 0x000000FFu) | (mem << 8),
            _ => mem,
        };
        GprLo[rt] = (ulong)(long)(int)val;
    }

    private void LoadWordRight(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        uint mem = _bus.Read32(addr & ~3u);
        int shift = (int)(addr & 3u);
        uint cur = (uint)GprLo[rt];
        uint val = shift switch
        {
            0 => mem,
            1 => (cur & 0xFF000000u) | (mem >> 8),
            2 => (cur & 0xFFFF0000u) | (mem >> 16),
            _ => (cur & 0xFFFFFF00u) | (mem >> 24),
        };
        GprLo[rt] = (ulong)(long)(int)val;
    }

    private void StoreWordLeft(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        uint aligned = addr & ~3u;
        uint cur = _bus.Read32(aligned);
        uint reg = (uint)GprLo[rt];
        uint val = (addr & 3u) switch
        {
            0 => (cur & 0xFFFFFF00u) | (reg >> 24),
            1 => (cur & 0xFFFF0000u) | (reg >> 16),
            2 => (cur & 0xFF000000u) | (reg >> 8),
            _ => reg,
        };
        _bus.Write32(aligned, val);
    }

    private void StoreWordRight(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        uint aligned = addr & ~3u;
        uint cur = _bus.Read32(aligned);
        uint reg = (uint)GprLo[rt];
        uint val = (addr & 3u) switch
        {
            0 => reg,
            1 => (cur & 0x000000FFu) | (reg << 8),
            2 => (cur & 0x0000FFFFu) | (reg << 16),
            _ => (cur & 0x00FFFFFFu) | (reg << 24),
        };
        _bus.Write32(aligned, val);
    }

    private void LoadDwordLeft(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        ulong mem = _bus.Read64(addr & ~7u);
        int byteOff = (int)(addr & 7u);
        int shift = (7 - byteOff) * 8;
        ulong mask = shift == 0 ? 0UL : (~0UL >> (64 - shift));
        GprLo[rt] = (GprLo[rt] & mask) | (mem << shift);
    }

    private void LoadDwordRight(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        ulong mem = _bus.Read64(addr & ~7u);
        int byteOff = (int)(addr & 7u);
        int shift = byteOff * 8;
        ulong mask = shift == 0 ? 0UL : (~0UL << (64 - shift));
        GprLo[rt] = (GprLo[rt] & mask) | (mem >> shift);
    }

    private void StoreDwordLeft(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        uint aligned = addr & ~7u;
        ulong cur = _bus.Read64(aligned);
        int byteOff = (int)(addr & 7u);
        int shift = (7 - byteOff) * 8;
        ulong mask = byteOff == 7 ? 0UL : (~0UL << ((byteOff + 1) * 8));
        _bus.Write64(aligned, (cur & mask) | (GprLo[rt] >> shift));
    }

    private void StoreDwordRight(int rs, int rt, int simm)
    {
        uint addr = (uint)((int)GprLo[rs] + simm);
        uint aligned = addr & ~7u;
        ulong cur = _bus.Read64(aligned);
        int byteOff = (int)(addr & 7u);
        int shift = byteOff * 8;
        ulong mask = byteOff == 0 ? 0UL : (~0UL >> (64 - shift));
        _bus.Write64(aligned, (cur & mask) | (GprLo[rt] << shift));
    }

    private void ExecuteSpecial(uint instr, uint pc, int rs, int rt, int rd, int shamt, uint funct)
    {
        switch (funct)
        {
            case 0x00: GprLo[rd] = (ulong)(long)((int)GprLo[rt] << shamt); break; // SLL
            case 0x02: GprLo[rd] = (ulong)(long)(int)((uint)GprLo[rt] >> shamt); break; // SRL
            case 0x03: GprLo[rd] = (ulong)(long)((int)GprLo[rt] >> shamt); break; // SRA
            case 0x04: GprLo[rd] = (ulong)(long)((int)GprLo[rt] << (int)(GprLo[rs] & 0x1F)); break; // SLLV
            case 0x06: GprLo[rd] = (ulong)(long)(int)((uint)GprLo[rt] >> (int)(GprLo[rs] & 0x1F)); break; // SRLV
            case 0x07: GprLo[rd] = (ulong)(long)((int)GprLo[rt] >> (int)(GprLo[rs] & 0x1F)); break; // SRAV
            case 0x08: ScheduleBranch((uint)GprLo[rs]); break; // JR
            case 0x09: // JALR
                uint target = (uint)GprLo[rs];
                GprLo[rd] = (ulong)(long)(int)(pc + 8);
                ScheduleBranch(target);
                break;
            case 0x0A: if (GprLo[rt] == 0) GprLo[rd] = GprLo[rs]; break; // MOVZ
            case 0x0B: if (GprLo[rt] != 0) GprLo[rd] = GprLo[rs]; break; // MOVN
            case 0x0C: // SYSCALL
                if (UseBiosExceptions) TriggerException(8, pc);
                else _kernel.HandleSyscall(this);
                break;
            case 0x0D: TriggerException(9, pc); break; // BREAK
            case 0x0F: break; // SYNC
            case 0x10: GprLo[rd] = Hi; break; // MFHI
            case 0x11: Hi = GprLo[rs]; break; // MTHI
            case 0x12: GprLo[rd] = Lo; break; // MFLO
            case 0x13: Lo = GprLo[rs]; break; // MTLO
            case 0x14: GprLo[rd] = GprLo[rt] << (int)(GprLo[rs] & 0x3F); break; // DSLLV
            case 0x16: GprLo[rd] = GprLo[rt] >> (int)(GprLo[rs] & 0x3F); break; // DSRLV
            case 0x17: GprLo[rd] = (ulong)((long)GprLo[rt] >> (int)(GprLo[rs] & 0x3F)); break; // DSRAV
            case 0x18: // MULT
            {
                long res = (long)(int)GprLo[rs] * (long)(int)GprLo[rt];
                Lo = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo;
                break;
            }
            case 0x19: // MULTU
            {
                ulong res = (ulong)(uint)GprLo[rs] * (ulong)(uint)GprLo[rt];
                Lo = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo;
                break;
            }
            case 0x1A: // DIV
            {
                int b = (int)GprLo[rt];
                int a = (int)GprLo[rs];
                if (b == -1 && a == int.MinValue) { Lo = unchecked((ulong)(long)int.MinValue); Hi = 0; }
                else if (b != 0) { Lo = (ulong)(long)(a / b); Hi = (ulong)(long)(a % b); }
                break;
            }
            case 0x1B: // DIVU
            {
                uint b = (uint)GprLo[rt];
                if (b != 0)
                {
                    uint a = (uint)GprLo[rs];
                    Lo = (ulong)(long)(int)(a / b);
                    Hi = (ulong)(long)(int)(a % b);
                }
                break;
            }
            case 0x20: case 0x21: GprLo[rd] = (ulong)(long)((int)GprLo[rs] + (int)GprLo[rt]); break; // ADD / ADDU
            case 0x22: case 0x23: GprLo[rd] = (ulong)(long)((int)GprLo[rs] - (int)GprLo[rt]); break; // SUB / SUBU
            case 0x24: GprLo[rd] = GprLo[rs] & GprLo[rt]; break; // AND
            case 0x25: GprLo[rd] = GprLo[rs] | GprLo[rt]; break; // OR
            case 0x26: GprLo[rd] = GprLo[rs] ^ GprLo[rt]; break; // XOR
            case 0x27: GprLo[rd] = ~(GprLo[rs] | GprLo[rt]); break; // NOR
            case 0x28: GprLo[rd] = Sa; break; // MFSA
            case 0x29: Sa = (uint)(GprLo[rs] & 0xF); break; // MTSA
            case 0x2A: GprLo[rd] = (long)GprLo[rs] < (long)GprLo[rt] ? 1UL : 0UL; break; // SLT
            case 0x2B: GprLo[rd] = GprLo[rs] < GprLo[rt] ? 1UL : 0UL; break; // SLTU
            case 0x2C: case 0x2D: GprLo[rd] = GprLo[rs] + GprLo[rt]; break; // DADD / DADDU
            case 0x2E: case 0x2F: GprLo[rd] = GprLo[rs] - GprLo[rt]; break; // DSUB / DSUBU
            case 0x38: GprLo[rd] = GprLo[rt] << shamt; break; // DSLL
            case 0x3A: GprLo[rd] = GprLo[rt] >> shamt; break; // DSRL
            case 0x3B: GprLo[rd] = (ulong)((long)GprLo[rt] >> shamt); break; // DSRA
            case 0x3C: GprLo[rd] = GprLo[rt] << (shamt + 32); break; // DSLL32
            case 0x3E: GprLo[rd] = GprLo[rt] >> (shamt + 32); break; // DSRL32
            case 0x3F: GprLo[rd] = (ulong)((long)GprLo[rt] >> (shamt + 32)); break; // DSRA32
        }
    }

    private void ExecuteRegimm(uint pc, int rs, int rt, uint target)
    {
        switch (rt)
        {
            case 0x00: if ((long)GprLo[rs] < 0) ScheduleBranch(target); break; // BLTZ
            case 0x01: if ((long)GprLo[rs] >= 0) ScheduleBranch(target); break; // BGEZ
            case 0x02: if ((long)GprLo[rs] < 0) ScheduleBranch(target); else _nullifyDelaySlot = true; break; // BLTZL
            case 0x03: if ((long)GprLo[rs] >= 0) ScheduleBranch(target); else _nullifyDelaySlot = true; break; // BGEZL
            case 0x10: GprLo[31] = (ulong)(long)(int)(pc + 8); if ((long)GprLo[rs] < 0) ScheduleBranch(target); break; // BLTZAL
            case 0x11: GprLo[31] = (ulong)(long)(int)(pc + 8); if ((long)GprLo[rs] >= 0) ScheduleBranch(target); break; // BGEZAL
            case 0x12: GprLo[31] = (ulong)(long)(int)(pc + 8); if ((long)GprLo[rs] < 0) ScheduleBranch(target); else _nullifyDelaySlot = true; break; // BLTZALL
            case 0x13: GprLo[31] = (ulong)(long)(int)(pc + 8); if ((long)GprLo[rs] >= 0) ScheduleBranch(target); else _nullifyDelaySlot = true; break; // BGEZALL
        }
    }

    private void ExecuteCop0(uint instr, uint branchTarget, int rs, int rt, int rd)
    {
        if (rs == 0x08) // BC0F / BC0T / BC0FL / BC0TL (CPCOND0 = DMAC PCR idle -> true)
        {
            bool cpCond0 = true;
            bool tf = (rt & 1) != 0;
            bool likely = (rt & 2) != 0;
            if (cpCond0 == tf) ScheduleBranch(branchTarget);
            else if (likely) _nullifyDelaySlot = true;
            return;
        }

        if ((rs & 0x10) != 0)
        {
            uint funct = instr & 0x3F;
            if (funct == 0x18) // ERET
            {
                if ((Cop0.Regs[R5900Cop0.Status] & 0x4) != 0)
                {
                    Cop0.Regs[R5900Cop0.Status] &= ~0x4u;
                    Pc = Cop0.Regs[R5900Cop0.ErrorEPC];
                }
                else
                {
                    Cop0.Regs[R5900Cop0.Status] &= ~0x2u;
                    Pc = Cop0.Regs[R5900Cop0.EPC];
                }
                _branchPending = false;
                _inDelaySlot = false;
                _pcOverridden = true;
            }
            else if (funct == 0x38) Cop0.Regs[R5900Cop0.Status] |= 0x10000u; // EI
            else if (funct == 0x39) Cop0.Regs[R5900Cop0.Status] &= ~0x10000u; // DI
            return;
        }

        switch (rs)
        {
            case 0x00: GprLo[rt] = (ulong)(long)(int)Cop0.Regs[rd]; break; // MFC0
            case 0x04: Cop0.Regs[rd] = (uint)GprLo[rt]; break; // MTC0
        }
    }

    private void ExecuteCop1(uint instr, uint branchTarget, int rs, int rt, int rd, int shamt, uint funct)
    {
        switch (rs)
        {
            case 0x00: GprLo[rt] = (ulong)(long)(int)BitConverter.SingleToInt32Bits(Fpr[rd]); break; // MFC1
            case 0x02: GprLo[rt] = rd == 0 ? 0x2E00UL : (ulong)(long)(int)Fcr31; break; // CFC1
            case 0x04: Fpr[rd] = BitConverter.UInt32BitsToSingle((uint)GprLo[rt]); break; // MTC1
            case 0x06: if (rd == 31) Fcr31 = (uint)GprLo[rt]; break; // CTC1
            case 0x08: // BC1F / BC1T / BC1FL / BC1TL
            {
                bool cond = (Fcr31 & (1u << 23)) != 0;
                bool tf = (rt & 1) != 0;
                bool likely = (rt & 2) != 0;
                if (cond == tf) ScheduleBranch(branchTarget);
                else if (likely) _nullifyDelaySlot = true;
                break;
            }
            case 0x10: // S (single precision)
                switch (funct)
                {
                    case 0x00: Fpr[shamt] = Fpr[rd] + Fpr[rt]; break; // ADD.S
                    case 0x01: Fpr[shamt] = Fpr[rd] - Fpr[rt]; break; // SUB.S
                    case 0x02: Fpr[shamt] = Fpr[rd] * Fpr[rt]; break; // MUL.S
                    case 0x03: Fpr[shamt] = Fpr[rt] != 0 ? Fpr[rd] / Fpr[rt] : 0f; break; // DIV.S
                    case 0x04: Fpr[shamt] = MathF.Sqrt(MathF.Abs(Fpr[rd])); break; // SQRT.S
                    case 0x05: Fpr[shamt] = MathF.Abs(Fpr[rd]); break; // ABS.S
                    case 0x06: Fpr[shamt] = Fpr[rd]; break; // MOV.S
                    case 0x07: Fpr[shamt] = -Fpr[rd]; break; // NEG.S
                    case 0x16: Fpr[shamt] = Fpr[rt] != 0 ? 1.0f / MathF.Sqrt(MathF.Abs(Fpr[rt])) : 0f; break; // RSQRT.S
                    case 0x18: FpuAcc = Fpr[rd] + Fpr[rt]; break; // ADDA.S
                    case 0x19: FpuAcc = Fpr[rd] - Fpr[rt]; break; // SUBA.S
                    case 0x1A: FpuAcc = Fpr[rd] * Fpr[rt]; break; // MULA.S
                    case 0x1C: Fpr[shamt] = FpuAcc + Fpr[rd] * Fpr[rt]; break; // MADD.S
                    case 0x1D: Fpr[shamt] = FpuAcc - Fpr[rd] * Fpr[rt]; break; // MSUB.S
                    case 0x1E: FpuAcc += Fpr[rd] * Fpr[rt]; break; // MADDA.S
                    case 0x1F: FpuAcc -= Fpr[rd] * Fpr[rt]; break; // MSUBA.S
                    case 0x24: Fpr[shamt] = BitConverter.Int32BitsToSingle((int)Fpr[rd]); break; // CVT.W.S
                    case 0x28: Fpr[shamt] = MathF.Max(Fpr[rd], Fpr[rt]); break; // MAX.S
                    case 0x29: Fpr[shamt] = MathF.Min(Fpr[rd], Fpr[rt]); break; // MIN.S
                    case 0x30: SetFpuCond(false); break; // C.F.S
                    case 0x32: SetFpuCond(Fpr[rd] == Fpr[rt]); break; // C.EQ.S
                    case 0x3C: SetFpuCond(Fpr[rd] < Fpr[rt]); break; // C.LT.S
                    case 0x3E: SetFpuCond(Fpr[rd] <= Fpr[rt]); break; // C.LE.S
                }
                break;
            case 0x14: // W -> S
                if (funct == 0x20) Fpr[shamt] = BitConverter.SingleToInt32Bits(Fpr[rd]);
                break;
        }
    }

    private void SetFpuCond(bool value)
    {
        if (value) Fcr31 |= 1u << 23;
        else Fcr31 &= ~(1u << 23);
    }

    private void ExecuteCop2(uint instr, int rs, int rt, int rd)
    {
        if (rs < 0x10)
        {
            switch (rs)
            {
                case 0x01:
                {
                    Vec128 v = _vu.Vf[rd];
                    GprLo[rt] = BitConverter.SingleToUInt32Bits(v.X) | ((ulong)BitConverter.SingleToUInt32Bits(v.Y) << 32);
                    GprHi[rt] = BitConverter.SingleToUInt32Bits(v.Z) | ((ulong)BitConverter.SingleToUInt32Bits(v.W) << 32);
                    break;
                }
                case 0x02: GprLo[rt] = (ulong)(long)(int)_vu.ReadCfc2(rd); break;
                case 0x05:
                    _vu.Vf[rd] = new Vec128
                    {
                        X = BitConverter.UInt32BitsToSingle((uint)(GprLo[rt] & 0xFFFFFFFF)),
                        Y = BitConverter.UInt32BitsToSingle((uint)(GprLo[rt] >> 32)),
                        Z = BitConverter.UInt32BitsToSingle((uint)(GprHi[rt] & 0xFFFFFFFF)),
                        W = BitConverter.UInt32BitsToSingle((uint)(GprHi[rt] >> 32)),
                    };
                    break;
                case 0x06: _vu.WriteCtc2(rd, (uint)GprLo[rt]); break;
            }
            return;
        }
        _vu.ExecuteMacro(instr);
    }

    private void ExecuteMmi(uint instr, int rs, int rt, int rd, int shamt, uint funct)
    {
        switch (funct)
        {
            case 0x00: // MADD
            {
                long acc = ((long)(int)Hi << 32) | (uint)Lo;
                long res = acc + (long)(int)GprLo[rs] * (int)GprLo[rt];
                Lo = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo;
                break;
            }
            case 0x01: // MADDU
            {
                ulong acc = ((ulong)(uint)Hi << 32) | (uint)Lo;
                ulong res = acc + (ulong)(uint)GprLo[rs] * (uint)GprLo[rt];
                Lo = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo;
                break;
            }
            case 0x04: // PLZCW
            {
                uint lo = (uint)GprLo[rs];
                uint hi = (uint)(GprLo[rs] >> 32);
                GprLo[rd] = (uint)CountLeadingSameBits(lo) | ((ulong)(uint)CountLeadingSameBits(hi) << 32);
                break;
            }
            case 0x10: GprLo[rd] = Hi1; break; // MFHI1
            case 0x11: Hi1 = GprLo[rs]; break; // MTHI1
            case 0x12: GprLo[rd] = Lo1; break; // MFLO1
            case 0x13: Lo1 = GprLo[rs]; break; // MTLO1
            case 0x18: // MULT1
            {
                long res = (long)(int)GprLo[rs] * (long)(int)GprLo[rt];
                Lo1 = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi1 = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo1;
                break;
            }
            case 0x19: // MULTU1
            {
                ulong res = (ulong)(uint)GprLo[rs] * (ulong)(uint)GprLo[rt];
                Lo1 = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi1 = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo1;
                break;
            }
            case 0x1A: // DIV1
            {
                int b = (int)GprLo[rt];
                int a = (int)GprLo[rs];
                if (b == -1 && a == int.MinValue) { Lo1 = unchecked((ulong)(long)int.MinValue); Hi1 = 0; }
                else if (b != 0) { Lo1 = (ulong)(long)(a / b); Hi1 = (ulong)(long)(a % b); }
                break;
            }
            case 0x1B: // DIVU1
            {
                uint b = (uint)GprLo[rt];
                if (b != 0) { uint a = (uint)GprLo[rs]; Lo1 = (ulong)(long)(int)(a / b); Hi1 = (ulong)(long)(int)(a % b); }
                break;
            }
            case 0x20: // MADD1
            {
                long acc = ((long)(int)Hi1 << 32) | (uint)Lo1;
                long res = acc + (long)(int)GprLo[rs] * (int)GprLo[rt];
                Lo1 = (ulong)(long)(int)(res & 0xFFFFFFFF);
                Hi1 = (ulong)(long)(int)(res >> 32);
                if (rd != 0) GprLo[rd] = Lo1;
                break;
            }
            case 0x30: GprLo[rd] = Lo; GprHi[rd] = Lo1; break; // PMFLO
            case 0x31: GprLo[rd] = Hi; GprHi[rd] = Hi1; break; // PMFHI
            case 0x32: Lo = GprLo[rs]; Lo1 = GprHi[rs]; break; // PMTLO
            case 0x33: Hi = GprLo[rs]; Hi1 = GprHi[rs]; break; // PMTHI
            case 0x08: // MMI0
            {
                uint sub = (uint)shamt;
                if (sub == 0x00) // PADDW
                {
                    GprLo[rd] = Pack2x32((int)GprLo[rs] + (int)GprLo[rt], (int)(GprLo[rs] >> 32) + (int)(GprLo[rt] >> 32));
                    GprHi[rd] = Pack2x32((int)GprHi[rs] + (int)GprHi[rt], (int)(GprHi[rs] >> 32) + (int)(GprHi[rt] >> 32));
                }
                else if (sub == 0x01) // PSUBW
                {
                    GprLo[rd] = Pack2x32((int)GprLo[rs] - (int)GprLo[rt], (int)(GprLo[rs] >> 32) - (int)(GprLo[rt] >> 32));
                    GprHi[rd] = Pack2x32((int)GprHi[rs] - (int)GprHi[rt], (int)(GprHi[rs] >> 32) - (int)(GprHi[rt] >> 32));
                }
                else if (sub == 0x0E) { GprLo[rd] = GprLo[rs]; GprHi[rd] = GprLo[rt]; } // PCPYLD
                else if (sub == 0x12) // PEXTLW
                {
                    GprLo[rd] = (uint)GprLo[rt] | ((ulong)(uint)GprLo[rs] << 32);
                    GprHi[rd] = (uint)(GprLo[rt] >> 32) | ((ulong)(uint)(GprLo[rs] >> 32) << 32);
                }
                break;
            }
            case 0x09: // MMI1
            {
                uint sub = (uint)shamt;
                if (sub == 0x0E) { GprLo[rd] = GprHi[rs]; GprHi[rd] = GprHi[rt]; } // PCPYUD
                else if (sub == 0x12) // PEXTUW
                {
                    GprLo[rd] = (uint)GprHi[rt] | ((ulong)(uint)GprHi[rs] << 32);
                    GprHi[rd] = (uint)(GprHi[rt] >> 32) | ((ulong)(uint)(GprHi[rs] >> 32) << 32);
                }
                break;
            }
            case 0x28: // MMI2
            {
                uint sub = (uint)shamt;
                if (sub == 0x12) { GprLo[rd] = GprLo[rs] & GprLo[rt]; GprHi[rd] = GprHi[rs] & GprHi[rt]; } // PAND
                else if (sub == 0x13) { GprLo[rd] = GprLo[rs] ^ GprLo[rt]; GprHi[rd] = GprHi[rs] ^ GprHi[rt]; } // PXOR
                break;
            }
            case 0x29: // MMI3
            {
                uint sub = (uint)shamt;
                if (sub == 0x12) { GprLo[rd] = GprLo[rs] | GprLo[rt]; GprHi[rd] = GprHi[rs] | GprHi[rt]; } // POR
                else if (sub == 0x13) { GprLo[rd] = ~(GprLo[rs] | GprLo[rt]); GprHi[rd] = ~(GprHi[rs] | GprHi[rt]); } // PNOR
                break;
            }
        }
    }

    private static ulong Pack2x32(int lo, int hi) => (uint)lo | ((ulong)(uint)hi << 32);

    private static int CountLeadingSameBits(uint val)
    {
        uint sign = val >> 31;
        uint flipped = sign != 0 ? ~val : val;
        int count = 0;
        for (int bit = 30; bit >= 0; bit--)
        {
            if (((flipped >> bit) & 1) != 0) break;
            count++;
        }
        return count;
    }
}
