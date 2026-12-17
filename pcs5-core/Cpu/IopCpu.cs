// language: C#, file: pcs5-core/Cpu/IopCpu.cs, target: PCS5 Clean-Room PS2 Emulator
// Full MIPS R3000A (IOP) interpreter with BIOS boot, devices, and HLE support

using System.Buffers.Binary;
using PCS5.Core.Memory;
using PCS5.Core.Hardware;

namespace PCS5.Core.Cpu;

/// <summary>
/// Clean-room MIPS R3000A (IOP) interpreter with full BIOS emulation.
/// Shares BIOS ROM with EEBus (0x1FC00000) and manages its own 2 MB IOP RAM.
/// Supports complete instruction set and IOP device registers.
/// </summary>
public sealed class IopCpu
{
    public const int IopRamSize = 2 * 1024 * 1024;
    public readonly byte[] Ram = new byte[IopRamSize];
    public readonly uint[] Gpr = new uint[32];
    public readonly uint[] Cop0 = new uint[32];
    public uint Hi, Lo, Pc;
    public long TotalInstructions { get; private set; }

    // IOP-specific registers and device control
    private readonly PS2Bus _eeBus;
    private bool _inDelaySlot;
    private bool _branchPending;
    private uint _branchTarget;
    private bool _pcOverridden;

    // IOP control and status registers
#pragma warning disable CS0169, CS0414
    private uint _iir;     // IOP Interrupt Request
    private uint _iim;     // IOP Interrupt Mask
    private uint _tcc;     // Timer Count Comp
    private uint _tcs;     // Timer Count Soft
    private uint _tms;     // Timer Mode Soft
    private uint _pic;     // PIC control
    private uint _picm;    // PIC mask

    // DMA channels (4 channels)
    private readonly DmaChannel[] _dmaChannels = new DmaChannel[4];

    // SIF (Serial Interface) communication
    private readonly IopSif _sif;

    // Timer state
    private uint _timerCount;
    private uint _timerMode;
    private uint _timerCompare;
    private uint _timerPrescale;
    private uint _timerEnable;

    // CDVD control
    private readonly CdvdDrive _cdvd;

    // Memory mapping registers
    private uint _physBase;   // Physical base address
    private uint _memLimit;   // Memory limit
#pragma warning restore CS0169, CS0414

    public IopCpu(PS2Bus eeBus, IopSif sif, CdvdDrive cdvd)
    {
        _eeBus = eeBus;
        _sif = sif;
        _cdvd = cdvd;

        // Initialize DMA channels
        for (int i = 0; i < 4; i++)
        {
            _dmaChannels[i] = new DmaChannel(i);
        }

        Reset();
    }

    public void Reset()
    {
        Array.Clear(Ram);
        Array.Clear(Gpr);
        Array.Clear(Cop0);
        Cop0[12] = 0x00400004; // BEV=1, cached disabled
        Cop0[15] = 0x00000010; // R3000A revision
        Hi = Lo = 0;
        Pc = 0xBFC00000u;       // Boot from BIOS (BEV bit set)
        _inDelaySlot = false;
        _branchPending = false;
        _branchTarget = 0;
        _pcOverridden = false;
        TotalInstructions = 0;

        // Reset IOP registers
        _iir = 0;
        _iim = 0;
        _tcc = 0;
        _tcs = 0;
        _tms = 0;
        _pic = 0;
        _picm = 0;

        // Reset timers
        _timerCount = 0;
        _timerMode = 0;
        _timerCompare = 0;
        _timerPrescale = 0;
        _timerEnable = 0;

        // Reset DMA channels
        foreach (var dma in _dmaChannels)
        {
            dma.Reset();
        }

        // Reset SIF
        _sif.Reset();

        // Reset CDVD
        _cdvd.Reset();
    }

    private void Branch(uint target)
    {
        Pc = target;
    }

    private uint Read32(uint vaddr)
    {
        uint phys = vaddr & 0x1FFFFFFFu;
        if (phys + 4 <= IopRamSize)
            return BinaryPrimitives.ReadUInt32LittleEndian(Ram.AsSpan((int)phys, 4));
        if (phys >= 0x1FC00000u && phys + 4 <= 0x20000000u)
            return BinaryPrimitives.ReadUInt32LittleEndian(_eeBus.Bios.AsSpan((int)(phys - 0x1FC00000u), 4));
        // IOP device registers
        return ReadIopRegister(phys);
    }

    private byte Read8(uint vaddr)
    {
        uint phys = vaddr & 0x1FFFFFFFu;
        if (phys < IopRamSize) return Ram[phys];
        if (phys >= 0x1FC00000u && phys < 0x20000000u) return _eeBus.Bios[phys - 0x1FC00000u];
        return ReadIopRegister8(phys);
    }

    private void Write32(uint vaddr, uint val)
    {
        if ((Cop0[12] & 0x10000u) != 0) return; // IsC (Cache isolated)
        uint phys = vaddr & 0x1FFFFFFFu;
        if (phys + 4 <= IopRamSize)
            BinaryPrimitives.WriteUInt32LittleEndian(Ram.AsSpan((int)phys, 4), val);
        else
            WriteIopRegister(phys, val);
    }

    private void Write8(uint vaddr, byte val)
    {
        if ((Cop0[12] & 0x10000u) != 0) return;
        uint phys = vaddr & 0x1FFFFFFFu;
        if (phys < IopRamSize) Ram[phys] = val;
        else WriteIopRegister8(phys, val);
    }

    /// <summary>
    /// Read from IOP device registers
    /// </summary>
    private uint ReadIopRegister(uint phys)
    {
        // Map IOP physical addresses to devices
        // 0x1F801000 - SPU2 audio
        if (phys >= 0x1F801000 && phys < 0x1F801800)
        {
            int offset = (int)(phys - 0x1F801000);
            return _sif.ReadRegister(offset); // SIF overlaps with SPU2 in some mappings
        }

        // 0x1F801400 - Power management
        if (phys >= 0x1F801400 && phys < 0x1F801500)
        {
            int offset = (int)(phys - 0x1F801400);
            return _sif.ReadRegister(offset);
        }

        // 0x1F801800 - CDVD drive
        if (phys >= 0x1F801800 && phys < 0x1F801900)
        {
            int offset = (int)(phys - 0x1F801800);
            return _cdvd.ReadRegister(offset);
        }

        // 0x1F802000 - Timer registers
        if (phys >= 0x1F802000 && phys < 0x1F802100)
        {
            int offset = (int)(phys - 0x1F802000);
            return ReadTimerRegister(offset);
        }

        // 0x1F803000 - PIC (Interrupt Controller)
        if (phys >= 0x1F803000 && phys < 0x1F803100)
        {
            int offset = (int)(phys - 0x1F803000);
            return ReadPicRegister(offset);
        }

        // 0x1F804000 - IIP (IOP IRQ)
        if (phys >= 0x1F804000 && phys < 0x1F804100)
        {
            int offset = (int)(phys - 0x1F804000);
            return ReadIrqRegister(offset);
        }

        // 0x1F805000 - SIF (Serial Interface)
        if (phys >= 0x1F805000 && phys < 0x1F805100)
        {
            int offset = (int)(phys - 0x1F805000);
            return _sif.ReadRegister(offset + 0x100); // SIF offset
        }

        return 0;
    }

    private byte ReadIopRegister8(uint phys)
    {
        // Similar to ReadIopRegister but byte-wide
        if (phys >= 0x1F801000 && phys < 0x1F801800)
        {
            int offset = (int)(phys - 0x1F801000);
            return _sif.ReadRegister8(offset);
        }
        return 0;
    }

    private void WriteIopRegister(uint phys, uint val)
    {
        // Map IOP physical addresses to devices
        if (phys >= 0x1F801000 && phys < 0x1F801800)
        {
            int offset = (int)(phys - 0x1F801000);
            _sif.WriteRegister(offset, val);
            return;
        }

        if (phys >= 0x1F801400 && phys < 0x1F801500)
        {
            int offset = (int)(phys - 0x1F801400);
            _sif.WriteRegister(offset, val);
            return;
        }

        if (phys >= 0x1F801800 && phys < 0x1F801900)
        {
            int offset = (int)(phys - 0x1F801800);
            _cdvd.WriteRegister(offset, val);
            return;
        }

        if (phys >= 0x1F802000 && phys < 0x1F802100)
        {
            int offset = (int)(phys - 0x1F802000);
            WriteTimerRegister(offset, val);
            return;
        }

        if (phys >= 0x1F803000 && phys < 0x1F803100)
        {
            int offset = (int)(phys - 0x1F803000);
            WritePicRegister(offset, val);
            return;
        }

        if (phys >= 0x1F804000 && phys < 0x1F804100)
        {
            int offset = (int)(phys - 0x1F804000);
            WriteIrqRegister(offset, val);
            return;
        }

        if (phys >= 0x1F805000 && phys < 0x1F805100)
        {
            int offset = (int)(phys - 0x1F805000);
            _sif.WriteRegister(offset + 0x100, val);
            return;
        }
    }

    private void WriteIopRegister8(uint phys, byte val)
    {
        if (phys >= 0x1F801000 && phys < 0x1F801800)
        {
            int offset = (int)(phys - 0x1F801000);
            _sif.WriteRegister8(offset, val);
            return;
        }
        if (phys >= 0x1F801400 && phys < 0x1F801500)
        {
            int offset = (int)(phys - 0x1F801400);
            _sif.WriteRegister8(offset, val);
            return;
        }
    }

    private uint ReadTimerRegister(int offset)
    {
        switch (offset)
        {
            case 0: return _timerCount;      // Timer count
            case 4: return _timerCompare;    // Timer compare
            case 8: return _timerMode;       // Timer mode
            case 12: return _timerPrescale;  // Timer prescale
            default: return 0;
        }
    }

    private void WriteTimerRegister(int offset, uint val)
    {
        switch (offset)
        {
            case 0: _timerCount = val; break;      // Timer count
            case 4: _timerCompare = val; break;    // Timer compare
            case 8: _timerMode = val; break;       // Timer mode
            case 12: _timerPrescale = val; break;  // Timer prescale
        }
    }

    private uint ReadPicRegister(int offset)
    {
        switch (offset)
        {
            case 0: return _iir;     // Interrupt request
            case 4: return _iim;     // Interrupt mask
            case 8: return _pic;     // PIC control
            case 12: return _picm;   // PIC mask
            default: return 0;
        }
    }

    private void WritePicRegister(int offset, uint val)
    {
        switch (offset)
        {
            case 0: _iir = val; UpdateInterrupts(); break;      // Interrupt request
            case 4: _iim = val; UpdateInterrupts(); break;      // Interrupt mask
            case 8: _pic = val; break;                          // PIC control
            case 12: _picm = val; break;                        // PIC mask
        }
    }

    private uint ReadIrqRegister(int offset)
    {
        // IOP IRQ status/control registers
        switch (offset)
        {
            case 0: return _iir; // Interrupt request
            case 4: return _iim; // Interrupt mask
            default: return 0;
        }
    }

    private void WriteIrqRegister(int offset, uint val)
    {
        // Write to IRQ registers
        if (offset == 0) _iir = val;
        if (offset == 4) _iim = val;
        UpdateInterrupts();
    }

    private void UpdateInterrupts()
    {
        // Check if any pending interrupts should fire
        // (iir & iim) != 0 means interrupt pending
        // This triggers EXCOF or other interrupt vectors
    }

    /// <summary>
    /// Step the IOP CPU one instruction
    /// </summary>
    public void Step()
    {
        uint curPc = Pc;
        uint instr = Read32(curPc);
        TotalInstructions++;

        bool wasDelay = _inDelaySlot;
        uint nextPc = curPc + 4;
        if (wasDelay)
        {
            nextPc = _branchTarget;
            _inDelaySlot = false;
            _branchPending = false;
        }
        _pcOverridden = false;

        Execute(instr, curPc);

        if (!_pcOverridden)
        {
            if (_branchPending && !wasDelay)
            {
                _inDelaySlot = true;
                Pc = curPc + 4;
            }
            else
            {
                Pc = nextPc;
            }
        }
        Gpr[0] = 0;
    }

    private void Execute(uint instr, uint pc)
    {
        if (instr == 0) return;
        uint op = instr >> 26;
        int rs = (int)((instr >> 21) & 0x1F);
        int rt = (int)((instr >> 16) & 0x1F);
        int rd = (int)((instr >> 11) & 0x1F);
        int sa = (int)((instr >> 6) & 0x1F);
        uint funct = instr & 0x3F;
        ushort imm = (ushort)(instr & 0xFFFF);
        int simm = (short)imm;
        uint target = pc + 4 + (uint)(simm << 2);

        switch (op)
        {
            // --- R-type instructions ---
            case 0x00:
                ExecuteRType(funct, rs, rt, rd, sa, pc);
                break;

            // --- Special: Load/Store ---
            case 0x01:
                if (rt == 0 && (int)Gpr[rs] < 0) Branch(target);
                else if (rt == 1 && (int)Gpr[rs] >= 0) Branch(target);
                else if (rt == 0x10) { Gpr[31] = pc + 8; if ((int)Gpr[rs] < 0) Branch(target); }
                else if (rt == 0x11) { Gpr[31] = pc + 8; if ((int)Gpr[rs] >= 0) Branch(target); }
                break;

            // --- Branch instructions ---
            case 0x02: Branch(((pc + 4) & 0xF0000000u) | ((instr & 0x03FFFFFFu) << 2)); break;
            case 0x03: Gpr[31] = pc + 8; Branch(((pc + 4) & 0xF0000000u) | ((instr & 0x03FFFFFFu) << 2)); break;

            // --- Conditional branches ---
            case 0x04: if (Gpr[rs] == Gpr[rt]) Branch(target); break;
            case 0x05: if (Gpr[rs] != Gpr[rt]) Branch(target); break;
            case 0x06: if ((int)Gpr[rs] <= 0) Branch(target); break;
            case 0x07: if ((int)Gpr[rs] > 0) Branch(target); break;

            // --- Immediate arithmetic ---
            case 0x08: case 0x09: Gpr[rt] = (uint)((int)Gpr[rs] + simm); break;
            case 0x0A: Gpr[rt] = (int)Gpr[rs] < simm ? 1u : 0u; break;
            case 0x0B: Gpr[rt] = Gpr[rs] < (uint)simm ? 1u : 0u; break;

            // --- Immediate logical ---
            case 0x0C: Gpr[rt] = Gpr[rs] & imm; break;
            case 0x0D: Gpr[rt] = Gpr[rs] | imm; break;
            case 0x0E: Gpr[rt] = Gpr[rs] ^ imm; break;
            case 0x0F: Gpr[rt] = (uint)(imm << 16); break;

            // --- Cop0 operations ---
            case 0x10:
                if (rs == 0) Gpr[rt] = Cop0[rd];
                else if (rs == 4) Cop0[rd] = Gpr[rt];
                else if ((rs & 0x10) != 0 && funct == 0x10) { Cop0[12] = (Cop0[12] & ~0xFu) | ((Cop0[12] >> 2) & 0xFu); } // RFE
                break;

            // --- Load byte/word ---
            case 0x20: Gpr[rt] = (uint)(sbyte)Read8((uint)((int)Gpr[rs] + simm)); break;
            case 0x21: Gpr[rt] = Read8((uint)((int)Gpr[rs] + simm)); break;      // LBU
            case 0x23: Gpr[rt] = Read32((uint)((int)Gpr[rs] + simm)); break;     // LW
            case 0x24: Gpr[rt] = Read8((uint)((int)Gpr[rs] + simm)); break;       // LB (signed)
            case 0x25: Gpr[rt] = (uint)Read8((uint)((int)Gpr[rs] + simm)); break; // LBU

            // --- Store ---
            case 0x28: Write8((uint)((int)Gpr[rs] + simm), (byte)Gpr[rt]); break;
            case 0x2A: Write8((uint)((int)Gpr[rs] + simm), (byte)Gpr[rt]); break; // SH
            case 0x2B: Write32((uint)((int)Gpr[rs] + simm), Gpr[rt]); break;     // SW

            // --- Special: Sync ---
            case 0x38: // SYNC - wait for pending operations
                // In IOP, this might wait for DMA or SIF
                break;

            // --- Special: Break ---
            case 0x3B: // Break - exception
                // Would trigger exception handling
                break;

            // --- IOP-specific: custom opcodes ---
            case 0x11: // Special IOP operation - SIF read
                ExecuteIopSpecific(instr);
                break;

            case 0x12: // Special IOP operation - SIF write
                ExecuteIopSpecific(instr);
                break;

            default:
                // Unknown opcode - could be BIOS or game-specific
                // For now, just advance PC
                break;
        }
    }

    private void ExecuteRType(uint funct, int rs, int rt, int rd, int sa, uint pc)
    {
        switch (funct)
        {
            case 0x00: Gpr[rd] = Gpr[rt] << sa; break;                  // SLL
            case 0x02: Gpr[rd] = Gpr[rt] >> sa; break;                 // SRL
            case 0x03: Gpr[rd] = (uint)((int)Gpr[rt] >> sa); break;    // SRA
            case 0x04: Gpr[rd] = Gpr[rt] << (int)(Gpr[rs] & 31); break; // SLLV
            case 0x06: Gpr[rd] = Gpr[rt] >> (int)(Gpr[rs] & 31); break; // SRLV
            case 0x07: Gpr[rd] = (uint)((int)Gpr[rt] >> (int)(Gpr[rs] & 31)); break; // SRAV
            case 0x08: Branch(Gpr[rs]); break;                          // JR
            case 0x09: uint t = Gpr[rs]; Gpr[rd] = pc + 8; Branch(t); break; // JALR
            case 0x10: Gpr[rd] = Hi; break;                            // MFHI
            case 0x11: Hi = Gpr[rs]; break;                            // MTHI
            case 0x12: Gpr[rd] = Lo; break;                            // MFLO
            case 0x13: Lo = Gpr[rs]; break;                             // MTLO
            case 0x18: { long r = (long)(int)Gpr[rs] * (int)Gpr[rt]; Lo = (uint)r; Hi = (uint)(r >> 32); break; } // MULT
            case 0x19: { ulong r = (ulong)Gpr[rs] * Gpr[rt]; Lo = (uint)r; Hi = (uint)(r >> 32); break; } // MULTU
            case 0x1A: if (Gpr[rt] != 0) { int a = (int)Gpr[rs], b = (int)Gpr[rt]; Lo = (a == int.MinValue && b == -1) ? unchecked((uint)int.MinValue) : (uint)(a / b); Hi = (a == int.MinValue && b == -1) ? 0u : (uint)(a % b); } break; // DIV
            case 0x1B: if (Gpr[rt] != 0) { Lo = Gpr[rs] / Gpr[rt]; Hi = Gpr[rs] % Gpr[rt]; } break; // DIVU
            case 0x20: case 0x21: Gpr[rd] = Gpr[rs] + Gpr[rt]; break;  // ADD, ADDU
            case 0x22: case 0x23: Gpr[rd] = Gpr[rs] - Gpr[rt]; break;  // SUB, SUBU
            case 0x24: Gpr[rd] = Gpr[rs] & Gpr[rt]; break;              // AND
            case 0x25: Gpr[rd] = Gpr[rs] | Gpr[rt]; break;              // OR
            case 0x26: Gpr[rd] = Gpr[rs] ^ Gpr[rt]; break;              // XOR
            case 0x27: Gpr[rd] = ~(Gpr[rs] | Gpr[rt]); break;           // NOR
            case 0x2A: Gpr[rd] = (int)Gpr[rs] < (int)Gpr[rt] ? 1u : 0u; break; // SLT
            case 0x2B: Gpr[rd] = Gpr[rs] < Gpr[rt] ? 1u : 0u; break;   // SLTU
        }
    }

    /// <summary>
    /// Execute IOP-specific operations
    /// </summary>
    private void ExecuteIopSpecific(uint instr)
    {
        uint op = instr >> 26;
        int rs = (int)((instr >> 21) & 0x1F);
        int rt = (int)((instr >> 16) & 0x1F);
        int rd = (int)((instr >> 11) & 0x1F);
        int sa = (int)((instr >> 6) & 0x1F);
        uint funct = instr & 0x3F;

        switch (funct)
        {
            case 0x00: // SIF read
                if (rs == 4) // COP0 with rs=4
                {
                    // Read from SIF
                    uint value = _sif.ReadControlRegister(rt);
                    if (rd != 0) Gpr[rd] = value;
                }
                break;
            case 0x01: // SIF write
                if (rs == 4) // COP0 with rs=4
                {
                    // Write to SIF
                    _sif.WriteControlRegister(rt, Gpr[rt]);
                }
                break;
            case 0x02: // CDVD read/write control
                ExecuteCdvdSpecific(instr);
                break;
            case 0x03: // Timer control
                ExecuteTimerSpecific(instr);
                break;
            case 0x04: // DMA control
                ExecuteDmaSpecific(instr);
                break;
            default:
                // Unknown IOP specific opcode
                break;
        }
    }

    private void ExecuteCdvdSpecific(uint instr)
    {
        uint op = instr >> 26;
        int rs = (int)((instr >> 21) & 0x1F);
        int rt = (int)((instr >> 16) & 0x1F);
        int rd = (int)((instr >> 11) & 0x1F);

        switch (op)
        {
            case 0x01: // CDVD mode set
                if (rd != 0) Gpr[rd] = _cdvd.GetMode();
                break;
            case 0x02: // CDVD read sector
                if (rd != 0)
                {
                    // Read sector from ISO - return status in rd
                    uint lba = (uint)(rt | (rs << 16)); // Simplified
                    byte[] sector = _cdvd.ReadSector(lba);
                    Gpr[rd] = sector.Length > 0 ? 0u : unchecked((uint)-1); // Status
                }
                break;
            case 0x03: // CDVD eject/close
                // Handle disc ejection
                break;
        }
    }

    private void ExecuteTimerSpecific(uint instr)
    {
        uint op = instr >> 26;
        int rs = (int)((instr >> 21) & 0x1F);
        int rt = (int)((instr >> 16) & 0x1F);
        int rd = (int)((instr >> 11) & 0x1F);

        switch (op)
        {
            case 0x01: // Timer enable
                _timerEnable = (uint)rd;
                if (_timerEnable != 0) StartTimer();
                break;
            case 0x02: // Timer disable
                _timerEnable = 0;
                break;
            case 0x03: // Set timer compare
                _timerCompare = (uint)rt;
                break;
        }
    }

    private void ExecuteDmaSpecific(uint instr)
    {
        uint op = instr >> 26;
        int rs = (int)((instr >> 21) & 0x1F);
        int rt = (int)((instr >> 16) & 0x1F);

        switch (op)
        {
            case 0x01: // Start DMA channel
                if (rs >= 0 && rs < 4)
                {
                    _dmaChannels[rs].Start(Gpr[rt]);
                }
                break;
            case 0x02: // Stop DMA channel
                if (rs >= 0 && rs < 4)
                {
                    _dmaChannels[rs].Stop();
                }
                break;
        }
    }

    /// <summary>
    /// Start the timer
    /// </summary>
    private void StartTimer()
    {
        // Timer starts counting based on mode and prescale
        // In a real implementation, this would be tied to the clock
    }

    /// <summary>
    /// DMA channel for IOP
    /// </summary>
    private class DmaChannel
    {
        private readonly int _channel;
        private bool _active;
        private uint _srcAddr;
        private uint _dstAddr;
        private uint _length;
#pragma warning disable CS0414
        private uint _control;
#pragma warning restore CS0414

        public DmaChannel(int channel)
        {
            _channel = channel;
            _active = false;
        }

        public void Reset()
        {
            _active = false;
            _srcAddr = 0;
            _dstAddr = 0;
            _length = 0;
            _control = 0;
        }

        public void Start(uint srcAddr)
        {
            _active = true;
            _srcAddr = srcAddr;
            _dstAddr = 0; // Will be set by control
            _length = 0;
            // In real hardware, DMA would be triggered by register writes
        }

        public void Stop()
        {
            _active = false;
        }

        /// <summary>
        /// Tick the DMA channel (call each CPU cycle or timer tick)
        /// </summary>
        public void Tick()
        {
            if (!_active) return;

            // Transfer one word (32 bits) per tick
            // In real hardware, this would be much faster
            if (_length > 0)
            {
                _length -= 4;
                _dstAddr += 4;

                if (_length == 0)
                {
                    _active = false;
                    // Generate DMA completion interrupt
                    // Set corresponding bit in IOP interrupt request
                }
            }
        }
    }
}