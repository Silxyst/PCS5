// language: C#, file: pcs5-core/State/BuiltinDemoRom.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Buffers.Binary;
using System.Text;

namespace PCS5.Core.State;

/// <summary>
/// Builds a genuine MIPS R5900 ELF32 PS2 executable in memory that drives
/// SetGsCrt, GIFtag PACKED packets, DMAC Channel 2 transfers, Gouraud-shaded
/// triangles/sprites and DualShock 2 interactive controls.
/// </summary>
public static class BuiltinDemoRom
{
    private sealed class MipsAsm
    {
        public uint BaseAddr { get; }
        private readonly List<uint> _words = new();
        private readonly Dictionary<string, int> _labels = new();
        private readonly List<(int wordIndex, string label, bool isJump)> _fixups = new();

        public MipsAsm(uint baseAddr) => BaseAddr = baseAddr;

        public uint CurrentAddr => BaseAddr + (uint)(_words.Count * 4);

        public void Mark(string label) => _labels[label] = _words.Count;

        public void Emit(uint word) => _words.Add(word);
        public void Nop() => Emit(0);

        public void Lui(int rt, ushort imm) => Emit((0x0Fu << 26) | ((uint)rt << 16) | imm);
        public void Ori(int rt, int rs, ushort imm) => Emit((0x0Du << 26) | ((uint)rs << 21) | ((uint)rt << 16) | imm);
        public void Andi(int rt, int rs, ushort imm) => Emit((0x0Cu << 26) | ((uint)rs << 21) | ((uint)rt << 16) | imm);
        public void Addiu(int rt, int rs, short imm) => Emit((0x09u << 26) | ((uint)rs << 21) | ((uint)rt << 16) | (ushort)imm);
        public void Slt(int rd, int rs, int rt) => Emit(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | 0x2Au);
        public void Addu(int rd, int rs, int rt) => Emit(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | 0x21u);
        public void Subu(int rd, int rs, int rt) => Emit(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | 0x23u);
        public void Sll(int rd, int rt, int sa) => Emit(((uint)rt << 16) | ((uint)rd << 11) | ((uint)(sa & 31) << 6) | 0x00u);
        public void Srl(int rd, int rt, int sa) => Emit(((uint)rt << 16) | ((uint)rd << 11) | ((uint)(sa & 31) << 6) | 0x02u);
        public void Lw(int rt, int rs, short off) => Emit((0x23u << 26) | ((uint)rs << 21) | ((uint)rt << 16) | (ushort)off);
        public void Sw(int rt, int rs, short off) => Emit((0x2Bu << 26) | ((uint)rs << 21) | ((uint)rt << 16) | (ushort)off);
        public void Syscall() => Emit(0x0Cu);

        public void Li32(int rt, uint val)
        {
            Lui(rt, (ushort)(val >> 16));
            if ((val & 0xFFFF) != 0) Ori(rt, rt, (ushort)(val & 0xFFFF));
        }

        public void Beq(int rs, int rt, string label)
        {
            _fixups.Add((_words.Count, label, false));
            Emit((0x04u << 26) | ((uint)rs << 21) | ((uint)rt << 16));
        }

        public void Bne(int rs, int rt, string label)
        {
            _fixups.Add((_words.Count, label, false));
            Emit((0x05u << 26) | ((uint)rs << 21) | ((uint)rt << 16));
        }

        public void J(string label)
        {
            _fixups.Add((_words.Count, label, true));
            Emit(0x02u << 26);
        }

        public void WriteStringAt(uint addr, byte[] bytes, out int wordAlignedLen)
        {
            // Stored in static segment right after code; helper appends data words
            throw new NotSupportedException();
        }

        public byte[] BuildBytes(uint stringAddr, string message)
        {
            foreach (var (idx, label, isJump) in _fixups)
            {
                int targetWord = _labels[label];
                if (isJump)
                {
                    uint targetAddr = BaseAddr + (uint)(targetWord * 4);
                    _words[idx] |= (targetAddr >> 2) & 0x03FFFFFFu;
                }
                else
                {
                    int delta = targetWord - (idx + 1);
                    _words[idx] |= (ushort)(short)delta;
                }
            }

            byte[] msgBytes = Encoding.ASCII.GetBytes(message + "\0");
            int codeBytesLen = _words.Count * 4;
            int totalBytes = Math.Max(codeBytesLen, (int)(stringAddr - BaseAddr) + msgBytes.Length);
            byte[] buf = new byte[totalBytes];
            for (int i = 0; i < _words.Count; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(i * 4, 4), _words[i]);
            }
            Buffer.BlockCopy(msgBytes, 0, buf, (int)(stringAddr - BaseAddr), msgBytes.Length);
            return buf;
        }
    }

    public static byte[] BuildDemoElf()
    {
        // Registers: $0=zero, $2=v0, $3=v1, $4=a0, $5=a1, $6=a2, $8..$15=t0..t7, $16..$23=s0..s7
        const uint CodeBase = 0x00100000u;
        const uint MsgAddr = 0x00101000u;
        const uint DmaBuf = 0x00200000u; // Uncached-safe EE RAM buffer for GIF packets

        var a = new MipsAsm(CodeBase);

        // 1. SetGsCrt(interlace=1, mode=2 (NTSC), ffmd=1) -> syscall 0x02
        a.Addiu(3, 0, 0x02);
        a.Addiu(4, 0, 1);
        a.Addiu(5, 0, 2);
        a.Addiu(6, 0, 1);
        a.Syscall();

        // 2. Log boot message via syscall 0x90
        a.Addiu(3, 0, 0x90);
        a.Li32(4, MsgAddr);
        a.Syscall();

        // 3. Setup GS Display Environment (SCISSOR_1=0..639 x 0..447, XYOFFSET_1=0, TEST_1=0, ALPHA_1=0)
        // Store at DmaBuf:
        // Q0: GIFtag (NLOOP=3, EOP=1, FLG=PACKED(0), NREG=1, REGS=A+D(0xE))
        a.Li32(16, DmaBuf); // $s0 = DmaBuf
        a.Li32(8, 0x00008003u); // lo[31:0]: NLOOP=3, EOP=1
        a.Sw(8, 16, 0);
        a.Li32(8, 0x10000000u); // lo[63:32]: NREG=1 (bits 60..63 -> word1 bit 28)
        a.Sw(8, 16, 4);
        a.Addiu(8, 0, 0x0E);     // hi[31:0]: REGS[0] = A+D (0xE)
        a.Sw(8, 16, 8);
        a.Sw(0, 16, 12);         // hi[63:32]: 0

        // Q1: SCISSOR_1 (0x40): X0=0, X1=639 (0x27F << 16), Y0=0, Y1=447 (0x1BF << 48 -> hi bit16)
        a.Li32(8, (639u << 16));
        a.Sw(8, 16, 16);
        a.Li32(8, (447u << 16));
        a.Sw(8, 16, 20);
        a.Addiu(8, 0, 0x40);
        a.Sw(8, 16, 24);
        a.Sw(0, 16, 28);

        // Q2: XYOFFSET_1 (0x18): 0, 0
        a.Sw(0, 16, 32);
        a.Sw(0, 16, 36);
        a.Addiu(8, 0, 0x18);
        a.Sw(8, 16, 40);
        a.Sw(0, 16, 44);

        // Q3: PRMODECONT (0x1A) = 1 (use PRIM)
        a.Addiu(8, 0, 1);
        a.Sw(8, 16, 48);
        a.Sw(0, 16, 52);
        a.Addiu(8, 0, 0x1A);
        a.Sw(8, 16, 56);
        a.Sw(0, 16, 60);

        // Kick DMAC Channel 2 (GIF): MADR=DmaBuf, QWC=4, CHCR=0x101 (DIR=1, STR=1)
        a.Li32(17, 0x1000A000u); // $s1 = D2_CHCR
        a.Sw(16, 17, 0x10); // D2_MADR
        a.Addiu(8, 0, 4);
        a.Sw(8, 17, 0x20);  // D2_QWC
        a.Addiu(8, 0, 0x101);
        a.Sw(8, 17, 0x00);  // D2_CHCR (Normal mode, Start)

        // State registers:
        // $s2 = frame counter
        // $s3 = cursor X (pixels, start 320)
        // $s4 = cursor Y (pixels, start 224)
        a.Addiu(18, 0, 0);
        a.Addiu(19, 0, 320);
        a.Addiu(20, 0, 224);

        // === Main Frame Loop ===
        a.Mark("frame_loop");

        // Poll DualShock 2 via syscall 0x91 -> $v0 bits 0..15 = active-low buttons
        a.Addiu(3, 0, 0x91);
        a.Syscall();
        // Bit 4=Up(0x10), 5=Right(0x20), 6=Down(0x40), 7=Left(0x80)
        // Invert buttons into $t0 so 1=pressed
        a.Li32(8, 0xFFFF);
        a.Subu(8, 8, 2); // $t0 = ~buttons (lower 16 bits)

        // Right (0x20)
        a.Andi(9, 8, 0x20);
        a.Beq(9, 0, "chk_left");
        a.Nop();
        a.Addiu(19, 19, 4);
        a.Mark("chk_left");
        a.Andi(9, 8, 0x80);
        a.Beq(9, 0, "chk_up");
        a.Nop();
        a.Addiu(19, 19, -4);
        a.Mark("chk_up");
        a.Andi(9, 8, 0x10);
        a.Beq(9, 0, "chk_down");
        a.Nop();
        a.Addiu(20, 20, -4);
        a.Mark("chk_down");
        a.Andi(9, 8, 0x40);
        a.Beq(9, 0, "clamp_cursor");
        a.Nop();
        a.Addiu(20, 20, 4);

        a.Mark("clamp_cursor");
        // Clamp X in [40..600]
        a.Addiu(9, 0, 40);
        a.Slt(10, 19, 9);
        a.Beq(10, 0, "cx_hi");
        a.Nop();
        a.Addiu(19, 0, 40);
        a.Mark("cx_hi");
        a.Addiu(9, 0, 600);
        a.Slt(10, 9, 19);
        a.Beq(10, 0, "cy_lo");
        a.Nop();
        a.Addiu(19, 0, 600);
        a.Mark("cy_lo");
        a.Addiu(9, 0, 40);
        a.Slt(10, 20, 9);
        a.Beq(10, 0, "cy_hi");
        a.Nop();
        a.Addiu(20, 0, 40);
        a.Mark("cy_hi");
        a.Addiu(9, 0, 408);
        a.Slt(10, 9, 20);
        a.Beq(10, 0, "build_gif");
        a.Nop();
        a.Addiu(20, 0, 408);

        // === Build GIF Packet at DmaBuf (15 Qwords total after tag = 16 Qwords) ===
        a.Mark("build_gif");
        // Animate offset $t4 = ((frame * 3) & 0xFF) - 128 -> bounce effect
        a.Sll(12, 18, 2);      // frame * 4
        a.Andi(12, 12, 0xFF);  // 0..255
        a.Addiu(13, 0, 128);
        a.Slt(14, 12, 13);     // $t6 = ($t4 < 128)
        a.Bne(14, 0, "tri_ready");
        a.Nop();
        a.Addiu(14, 0, 255);
        a.Subu(12, 14, 12);    // triangle wave 0..127..0
        a.Mark("tri_ready");
        a.Addiu(12, 12, -64);  // -64..+63

        // GIFtag at DmaBuf+0: NLOOP=15, EOP=1, PACKED, NREG=1, A+D (0xE)
        a.Li32(8, 0x0000800Fu);
        a.Sw(8, 16, 0);
        a.Li32(8, 0x10000000u);
        a.Sw(8, 16, 4);
        a.Addiu(8, 0, 0x0E);
        a.Sw(8, 16, 8);
        a.Sw(0, 16, 12);

        // Helper macro in C# to emit A+D qword at offset (slot * 16)
        int slot = 1;
        void EmitADConst(ulong data, byte reg)
        {
            short off = (short)(slot * 16);
            a.Li32(8, (uint)(data & 0xFFFFFFFF));
            a.Sw(8, 16, off);
            a.Li32(8, (uint)(data >> 32));
            a.Sw(8, 16, (short)(off + 4));
            a.Addiu(8, 0, reg);
            a.Sw(8, 16, (short)(off + 8));
            a.Sw(0, 16, (short)(off + 12));
            slot++;
        }

        // 1) Clear Screen Sprite: PRIM=6 (Sprite), RGBAQ=#060D1E, XYZ2(0,0), XYZ2(640*16, 448*16)
        EmitADConst(6, 0x00); // PRIM=Sprite
        EmitADConst(0x3F800000801E0D06UL, 0x01); // RGBAQ deep PS5 midnight blue
        EmitADConst(0, 0x05); // XYZ2 (0,0)
        EmitADConst(((448UL * 16) << 16) | (640UL * 16), 0x05); // XYZ2 (640,448)

        // 2) Horizon PS5 Wave Accent Ribbon (Sprite with alpha blend): PRIM=0x46 (Sprite + ABE)
        EmitADConst(0x46, 0x00);
        EmitADConst(0x3F80000040804000UL, 0x01); // translucent blue band
        EmitADConst(((240UL * 16) << 16) | 0UL, 0x05);
        EmitADConst(((448UL * 16) << 16) | (640UL * 16), 0x05);

        // 3) Animated Gouraud Triangle (PRIM = 0x0B -> Triangle + Gouraud IIP=1):
        EmitADConst(0x0B, 0x00);

        // Vertex 0 (top apex): X = (320 + $t4)*16, Y = (86)*16, Color = Cyan (#58C4FF)
        EmitADConst(0x3F80000080FFC458UL, 0x01); // Cyan
        short offV0 = (short)(slot * 16);
        a.Addiu(8, 12, 320); // 320 + wave
        a.Sll(8, 8, 4);      // * 16
        a.Li32(9, (86u * 16u) << 16);
        a.Addu(8, 8, 9);
        a.Sw(8, 16, offV0);
        a.Sw(0, 16, (short)(offV0 + 4));
        a.Addiu(8, 0, 0x05);
        a.Sw(8, 16, (short)(offV0 + 8));
        a.Sw(0, 16, (short)(offV0 + 12));
        slot++;

        // Vertex 1 (bottom-left): X = (190 - $t4)*16, Y = (335)*16, Color = PS Blue (#0070D1)
        EmitADConst(0x3F80000080D17000UL, 0x01);
        short offV1 = (short)(slot * 16);
        a.Addiu(8, 0, 190);
        a.Subu(8, 8, 12);
        a.Sll(8, 8, 4);
        a.Li32(9, (335u * 16u) << 16);
        a.Addu(8, 8, 9);
        a.Sw(8, 16, offV1);
        a.Sw(0, 16, (short)(offV1 + 4));
        a.Addiu(8, 0, 0x05);
        a.Sw(8, 16, (short)(offV1 + 8));
        a.Sw(0, 16, (short)(offV1 + 12));
        slot++;

        // Vertex 2 (bottom-right): X = (450 - $t4)*16, Y = (335)*16, Color = Gold/Amber (#F5C451)
        EmitADConst(0x3F8000008051C4F5UL, 0x01);
        short offV2 = (short)(slot * 16);
        a.Addiu(8, 0, 450);
        a.Subu(8, 8, 12);
        a.Sll(8, 8, 4);
        a.Li32(9, (335u * 16u) << 16);
        a.Addu(8, 8, 9);
        a.Sw(8, 16, offV2);
        a.Sw(0, 16, (short)(offV2 + 4));
        a.Addiu(8, 0, 0x05);
        a.Sw(8, 16, (short)(offV2 + 8));
        a.Sw(0, 16, (short)(offV2 + 12));
        slot++;

        // 4) Interactive DualShock 2 Cursor Diamond/Square Sprite centered at ($s3, $s4)
        EmitADConst(0x06, 0x00); // PRIM = Sprite
        EmitADConst(0x3F80000080FFFFFFUL, 0x01); // White focus ring block

        // Top-left (cx - 12, cy - 12)
        short offC0 = (short)(slot * 16);
        a.Addiu(8, 19, -12);
        a.Sll(8, 8, 4);
        a.Addiu(9, 20, -12);
        a.Sll(9, 9, 20); // * 16 << 16
        a.Addu(8, 8, 9);
        a.Sw(8, 16, offC0);
        a.Sw(0, 16, (short)(offC0 + 4));
        a.Addiu(8, 0, 0x05);
        a.Sw(8, 16, (short)(offC0 + 8));
        a.Sw(0, 16, (short)(offC0 + 12));
        slot++;

        // Bottom-right (cx + 12, cy + 12)
        short offC1 = (short)(slot * 16);
        a.Addiu(8, 19, 12);
        a.Sll(8, 8, 4);
        a.Addiu(9, 20, 12);
        a.Sll(9, 9, 20);
        a.Addu(8, 8, 9);
        a.Sw(8, 16, offC1);
        a.Sw(0, 16, (short)(offC1 + 4));
        a.Addiu(8, 0, 0x05);
        a.Sw(8, 16, (short)(offC1 + 8));
        a.Sw(0, 16, (short)(offC1 + 12));
        slot++;

        // Update GIFtag NLOOP in DmaBuf[0] to exact (slot - 1)
        int nloop = slot - 1;
        a.Li32(8, (uint)(0x00008000 | nloop));
        a.Sw(8, 16, 0);

        // Kick DMAC Channel 2 (GIF): MADR=DmaBuf, QWC=slot, CHCR=0x101
        a.Sw(16, 17, 0x10);
        a.Addiu(8, 0, (short)slot);
        a.Sw(8, 17, 0x20);
        a.Addiu(8, 0, 0x101);
        a.Sw(8, 17, 0x00);

        // Increment frame counter ($s2)
        a.Addiu(18, 18, 1);

        // Wait VSync / Yield frame via syscall 0x92
        a.Addiu(3, 0, 0x92);
        a.Syscall();

        a.J("frame_loop");
        a.Nop();

        byte[] codeSegment = a.BuildBytes(MsgAddr, "PCS5 MIPS R5900 Tech Demo booted! DMAC+GIF+GS active.");

        // Wrap in valid ELF32 Little-Endian MIPS executable header (52 bytes + 1 PHDR of 32 bytes)
        const int EhSize = 52;
        const int PhSize = 32;
        const int SegmentOffset = EhSize + PhSize;
        byte[] elf = new byte[SegmentOffset + codeSegment.Length];

        elf[0] = 0x7F; elf[1] = (byte)'E'; elf[2] = (byte)'L'; elf[3] = (byte)'F';
        elf[4] = 1; // ELFCLASS32
        elf[5] = 1; // ELFDATA2LSB
        elf[6] = 1; // EV_CURRENT
        BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(16, 2), 2);     // ET_EXEC
        BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(18, 2), 8);     // EM_MIPS
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(20, 4), 1);     // EV_CURRENT
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(24, 4), CodeBase); // e_entry
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(28, 4), EhSize);   // e_phoff
        BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(40, 2), EhSize);   // e_ehsize
        BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(42, 2), PhSize);   // e_phentsize
        BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(44, 2), 1);        // e_phnum

        // Program Header (PT_LOAD = 1)
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 0, 4), 1);                 // p_type
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 4, 4), SegmentOffset);     // p_offset
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 8, 4), CodeBase);          // p_vaddr
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 12, 4), CodeBase);         // p_paddr
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 16, 4), (uint)codeSegment.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 20, 4), (uint)codeSegment.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 24, 4), 7);                 // PF_R|W|X
        BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(EhSize + 28, 4), 16);                // p_align

        Buffer.BlockCopy(codeSegment, 0, elf, SegmentOffset, codeSegment.Length);
        return elf;
    }
}
