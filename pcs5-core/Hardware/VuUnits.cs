// language: C#, file: pcs5-core/Hardware/VuUnits.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace PCS5.Core.Hardware;

[StructLayout(LayoutKind.Sequential)]
public struct Vec128
{
    public float X;
    public float Y;
    public float Z;
    public float W;
}

public sealed class VuUnits
{
    public readonly Vec128[] Vf = new Vec128[32];
    public readonly ushort[] Vi = new ushort[16];
    public float AccX, AccY, AccZ, AccW;
    public float Q = 1.0f;
    public float P = 1.0f;
    public uint StatusFlags;
    public uint MacFlags;
    public uint ClipFlags;

    // VU1 Micro-mode state
    public readonly Vec128[] Vu1Vf = new Vec128[32];
    public readonly ushort[] Vu1Vi = new ushort[16];
    public uint LastVu1Pc;
    public long Vu1Runs { get; private set; }

    // VU code/data memory for save state / micro-program execution
    public byte[] Vu0Code { get; set; } = new byte[16 * 1024];
    public byte[] Vu0Data { get; set; } = new byte[16 * 1024];
    public byte[] Vu1Code { get; set; } = new byte[64 * 1024];
    public byte[] Vu1Data { get; set; } = new byte[64 * 1024];

    public void Reset()
    {
        Array.Clear(Vf);
        Array.Clear(Vi);
        Array.Clear(Vu1Vf);
        Array.Clear(Vu1Vi);
        Vf[0] = new Vec128 { X = 0f, Y = 0f, Z = 0f, W = 1f };
        Vu1Vf[0] = new Vec128 { X = 0f, Y = 0f, Z = 0f, W = 1f };
        AccX = AccY = AccZ = AccW = 0f;
        Q = 1f;
        P = 1f;
        StatusFlags = MacFlags = ClipFlags = 0;
        LastVu1Pc = 0;
        Vu1Runs = 0;
    }

    public uint ReadCfc2(int reg) => reg switch
    {
        16 => StatusFlags,
        17 => MacFlags,
        18 => ClipFlags,
        21 => BitConverter.SingleToUInt32Bits(Q),
        22 => BitConverter.SingleToUInt32Bits(P),
        < 16 => Vi[reg],
        _ => 0,
    };

    public void WriteCtc2(int reg, uint val)
    {
        if (reg > 0 && reg < 16) Vi[reg] = (ushort)val;
        else if (reg == 16) StatusFlags = val;
        else if (reg == 17) MacFlags = val;
        else if (reg == 18) ClipFlags = val;
        else if (reg == 21) Q = BitConverter.UInt32BitsToSingle(val);
        else if (reg == 22) P = BitConverter.UInt32BitsToSingle(val);
    }

    public void ExecuteMacro(uint instr)
    {
        uint funct = instr & 0x3F;
        int ft = (int)((instr >> 16) & 0x1F);
        int fs = (int)((instr >> 11) & 0x1F);
        int fd = (int)((instr >> 6) & 0x1F);
        byte dest = (byte)((instr >> 21) & 0xF);

        if ((instr & 0x1FF) == 0x2FF) return;

        Vec128 a = Vf[fs];
        Vec128 b = Vf[ft];
        Vec128 res = fd == 0 ? default : Vf[fd];
        bool doX = (dest & 0x8) != 0;
        bool doY = (dest & 0x4) != 0;
        bool doZ = (dest & 0x2) != 0;
        bool doW = (dest & 0x1) != 0;

        switch (funct)
        {
            case 0x28:
                if (doX) res.X = a.X + b.X; if (doY) res.Y = a.Y + b.Y; if (doZ) res.Z = a.Z + b.Z; if (doW) res.W = a.W + b.W;
                break;
            case 0x2C:
                if (doX) res.X = a.X - b.X; if (doY) res.Y = a.Y - b.Y; if (doZ) res.Z = a.Z - b.Z; if (doW) res.W = a.W - b.W;
                break;
            case 0x2A:
                if (doX) res.X = a.X * b.X; if (doY) res.Y = a.Y * b.Y; if (doZ) res.Z = a.Z * b.Z; if (doW) res.W = a.W * b.W;
                break;
            case 0x29:
                if (doX) res.X = AccX + a.X * b.X; if (doY) res.Y = AccY + a.Y * b.Y; if (doZ) res.Z = AccZ + a.Z * b.Z; if (doW) res.W = AccW + a.W * b.W;
                break;
            case 0x2B:
                if (doX) res.X = MathF.Max(a.X, b.X); if (doY) res.Y = MathF.Max(a.Y, b.Y); if (doZ) res.Z = MathF.Max(a.Z, b.Z); if (doW) res.W = MathF.Max(a.W, b.W);
                break;
            case 0x2F:
                if (doX) res.X = MathF.Min(a.X, b.X); if (doY) res.Y = MathF.Min(a.Y, b.Y); if (doZ) res.Z = MathF.Min(a.Z, b.Z); if (doW) res.W = MathF.Min(a.W, b.W);
                break;
        }

        if (fd != 0) Vf[fd] = res;
        Vf[0] = new Vec128 { X = 0f, Y = 0f, Z = 0f, W = 1f };
    }

    public void ExecuteVu1MicroProgram(uint startBytePc, byte[] vu1Code, byte[] vu1Data, Gif gif, uint itop)
    {
        Vu1Runs++;
        uint pc = startBytePc & 0x3FF8u;
        float accX = 0, accY = 0, accZ = 0, accW = 0;
        float qReg = 1.0f;
        bool stopAfterDelay = false;

        for (int step = 0; step < 32768; step++)
        {
            if (pc + 8 > (uint)vu1Code.Length) break;
            uint lower = BinaryPrimitives.ReadUInt32LittleEndian(vu1Code.AsSpan((int)pc, 4));
            uint upper = BinaryPrimitives.ReadUInt32LittleEndian(vu1Code.AsSpan((int)pc + 4, 4));
            uint nextPc = (pc + 8) & 0x3FF8u;

            bool eBit = ((upper >> 30) & 1) != 0; // E-bit ends microprogram after next delay instruction
            bool iBit = ((upper >> 31) & 1) != 0;

            ExecuteVuUpper(upper, ref accX, ref accY, ref accZ, ref accW);

            if (iBit)
            {
                // LOI loads 32-bit float immediate into Q/I, treated harmlessly here
            }
            else
            {
                ExecuteVuLower(lower, pc, ref nextPc, vu1Data, gif, itop, ref qReg);
            }

            Vu1Vf[0] = new Vec128 { X = 0, Y = 0, Z = 0, W = 1 };
            Vu1Vi[0] = 0;
            pc = nextPc;
            LastVu1Pc = pc;

            if (stopAfterDelay) break;
            if (eBit) stopAfterDelay = true;
        }
    }

    private void ExecuteVuUpper(uint upper, ref float accX, ref float accY, ref float accZ, ref float accW)
    {
        uint funct = upper & 0x3F;
        if (funct == 0x2F || (upper & 0x7FF) == 0x2FF) return; // NOP
        int fd = (int)((upper >> 6) & 0x1F);
        int fs = (int)((upper >> 11) & 0x1F);
        int ft = (int)((upper >> 16) & 0x1F);
        byte dest = (byte)((upper >> 21) & 0xF);
        bool doX = (dest & 8) != 0, doY = (dest & 4) != 0, doZ = (dest & 2) != 0, doW = (dest & 1) != 0;

        Vec128 a = Vu1Vf[fs], b = Vu1Vf[ft], r = fd == 0 ? default : Vu1Vf[fd];
        switch (funct)
        {
            case 0x28: // ADD
                if (doX) r.X = a.X + b.X; if (doY) r.Y = a.Y + b.Y; if (doZ) r.Z = a.Z + b.Z; if (doW) r.W = a.W + b.W;
                if (fd != 0) Vu1Vf[fd] = r;
                break;
            case 0x2C: // SUB
                if (doX) r.X = a.X - b.X; if (doY) r.Y = a.Y - b.Y; if (doZ) r.Z = a.Z - b.Z; if (doW) r.W = a.W - b.W;
                if (fd != 0) Vu1Vf[fd] = r;
                break;
            case 0x2A: // MUL
                if (doX) r.X = a.X * b.X; if (doY) r.Y = a.Y * b.Y; if (doZ) r.Z = a.Z * b.Z; if (doW) r.W = a.W * b.W;
                if (fd != 0) Vu1Vf[fd] = r;
                break;
            case 0x29: // MADD
                if (doX) r.X = accX + a.X * b.X; if (doY) r.Y = accY + a.Y * b.Y; if (doZ) r.Z = accZ + a.Z * b.Z; if (doW) r.W = accW + a.W * b.W;
                if (fd != 0) Vu1Vf[fd] = r;
                break;
            case 0x2D: // MSUB
                if (doX) r.X = accX - a.X * b.X; if (doY) r.Y = accY - a.Y * b.Y; if (doZ) r.Z = accZ - a.Z * b.Z; if (doW) r.W = accW - a.W * b.W;
                if (fd != 0) Vu1Vf[fd] = r;
                break;
            case 0x3C: // Special2 (ADDA / MULA / MADDA / FTOI0 / ITOF0 / ABS)
            {
                uint op2 = ((upper >> 6) & 0x1F) | ((upper & 0x3) << 5);
                if (op2 == 0x1E || op2 == 0x5E) // MULA
                {
                    if (doX) accX = a.X * b.X; if (doY) accY = a.Y * b.Y; if (doZ) accZ = a.Z * b.Z; if (doW) accW = a.W * b.W;
                }
                else if (op2 == 0x1C) // ADDA
                {
                    if (doX) accX = a.X + b.X; if (doY) accY = a.Y + b.Y; if (doZ) accZ = a.Z + b.Z; if (doW) accW = a.W + b.W;
                }
                else if (op2 == 0x1D) // MADDA
                {
                    if (doX) accX += a.X * b.X; if (doY) accY += a.Y * b.Y; if (doZ) accZ += a.Z * b.Z; if (doW) accW += a.W * b.W;
                }
                break;
            }
        }
    }

    private void ExecuteVuLower(uint lower, uint curPc, ref uint nextPc, byte[] vu1Data, Gif gif, uint itop, ref float qReg)
    {
        uint op = lower >> 25;
        int ft = (int)((lower >> 16) & 0x1F);
        int fs = (int)((lower >> 11) & 0x1F);
        int fd = (int)((lower >> 6) & 0x1F);
        short imm11 = (short)(((int)(lower & 0x7FF) << 21) >> 21);

        if (op == 0x40) // Lower special (0x80000000)
        {
            uint sub = lower & 0x3F;
            if (sub == 0x3C)
            {
                uint sub2 = ((lower >> 6) & 0x1F) | ((lower & 0x3) << 5);
                switch (sub2)
                {
                    case 0x30: Vu1Vf[ft] = Vu1Vf[fs]; break; // MOVE
                    case 0x34: // LQI
                    {
                        int addr = (Vu1Vi[fs] * 16) & 0x3FF0;
                        Vu1Vf[ft] = ReadVec(vu1Data, addr);
                        Vu1Vi[fs]++;
                        break;
                    }
                    case 0x35: // SQI
                    {
                        int addr = (Vu1Vi[ft] * 16) & 0x3FF0;
                        WriteVec(vu1Data, addr, Vu1Vf[fs]);
                        Vu1Vi[ft]++;
                        break;
                    }
                    case 0x6C: // XGKICK
                    {
                        int kickAddr = (Vu1Vi[fs] * 16) & 0x3FF0;
                        KickGifFromVu1(vu1Data, kickAddr, gif);
                        break;
                    }
                    case 0x68: // XTOP
                        Vu1Vi[ft] = (ushort)itop;
                        break;
                }
            }
            else if (sub == 0x30) Vu1Vi[fd] = (ushort)(Vu1Vi[fs] + Vu1Vi[ft]); // IADD
            else if (sub == 0x31) Vu1Vi[fd] = (ushort)(Vu1Vi[fs] - Vu1Vi[ft]); // ISUB
            else if (sub == 0x32) Vu1Vi[fd] = (ushort)(Vu1Vi[fs] + ((lower >> 6) & 0x1F)); // IADDI
            return;
        }

        switch (op)
        {
            case 0x00: // LQ
                Vu1Vf[ft] = ReadVec(vu1Data, ((Vu1Vi[fs] + imm11) * 16) & 0x3FF0);
                break;
            case 0x01: // SQ
                WriteVec(vu1Data, ((Vu1Vi[ft] + imm11) * 16) & 0x3FF0, Vu1Vf[fs]);
                break;
            case 0x04: // IADDIU
                Vu1Vi[ft] = (ushort)(Vu1Vi[fs] + (lower & 0x7FFF));
                break;
            case 0x08: // B
                nextPc = (uint)((int)curPc + 8 + imm11 * 8) & 0x3FF8u;
                break;
            case 0x09: // BAL
                Vu1Vi[ft] = (ushort)((curPc + 16) / 8);
                nextPc = (uint)((int)curPc + 8 + imm11 * 8) & 0x3FF8u;
                break;
            case 0x0A: // JR
                nextPc = (uint)(Vu1Vi[fs] * 8) & 0x3FF8u;
                break;
            case 0x10: // IBEQ
                if (Vu1Vi[ft] == Vu1Vi[fs]) nextPc = (uint)((int)curPc + 8 + imm11 * 8) & 0x3FF8u;
                break;
            case 0x11: // IBNE
                if (Vu1Vi[ft] != Vu1Vi[fs]) nextPc = (uint)((int)curPc + 8 + imm11 * 8) & 0x3FF8u;
                break;
        }
    }

    private static Vec128 ReadVec(byte[] mem, int addr) => new()
    {
        X = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(mem.AsSpan(addr, 4))),
        Y = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(mem.AsSpan(addr + 4, 4))),
        Z = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(mem.AsSpan(addr + 8, 4))),
        W = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(mem.AsSpan(addr + 12, 4))),
    };

    private static void WriteVec(byte[] mem, int addr, Vec128 v)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(addr, 4), BitConverter.SingleToUInt32Bits(v.X));
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(addr + 4, 4), BitConverter.SingleToUInt32Bits(v.Y));
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(addr + 8, 4), BitConverter.SingleToUInt32Bits(v.Z));
        BinaryPrimitives.WriteUInt32LittleEndian(mem.AsSpan(addr + 12, 4), BitConverter.SingleToUInt32Bits(v.W));
    }

    private static void KickGifFromVu1(byte[] vu1Data, int byteOffset, Gif gif)
    {
        int safety = 0;
        while (safety++ < 1024 && byteOffset + 16 <= vu1Data.Length)
        {
            ulong tagLo = BinaryPrimitives.ReadUInt64LittleEndian(vu1Data.AsSpan(byteOffset, 8));
            ulong tagHi = BinaryPrimitives.ReadUInt64LittleEndian(vu1Data.AsSpan(byteOffset + 8, 8));
            gif.WriteQword(tagLo, tagHi);
            byteOffset += 16;

            int nloop = (int)(tagLo & 0x7FFF);
            bool eop = ((tagLo >> 15) & 1) != 0;
            int flg = (int)((tagLo >> 58) & 0x3);
            int rawNreg = (int)((tagLo >> 60) & 0xF);
            int nreg = rawNreg == 0 ? 16 : rawNreg;
            int qwords = flg == 0 ? nloop * nreg : (flg == 1 ? (nloop * nreg + 1) / 2 : nloop);

            for (int i = 0; i < qwords && byteOffset + 16 <= vu1Data.Length; i++)
            {
                ulong lo = BinaryPrimitives.ReadUInt64LittleEndian(vu1Data.AsSpan(byteOffset, 8));
                ulong hi = BinaryPrimitives.ReadUInt64LittleEndian(vu1Data.AsSpan(byteOffset + 8, 8));
                gif.WriteQword(lo, hi);
                byteOffset += 16;
            }
            if (eop) break;
        }
    }
}
