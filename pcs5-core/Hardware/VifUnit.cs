// language: C#, file: pcs5-core/Hardware/VifUnit.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Buffers.Binary;

namespace PCS5.Core.Hardware;

public sealed class VifUnit
{
    private readonly int _unitIndex; // 0 = VIF0, 1 = VIF1
    private readonly byte[] _vuCode;
    private readonly byte[] _vuData;
    private readonly VuUnits _vu;
    private readonly Gif _gif;

    public uint Stat;
    public uint Fbrst;
    public uint Err;
    public uint Mark;
    public uint Cycle;
    public uint Mode;
    public uint Mask;
    public uint Base;
    public uint Offset;
    public uint Top;
    public uint Itop;
    public uint Itops;
    public readonly uint[] Row = new uint[4];
    public readonly uint[] Col = new uint[4];

    private enum VifState { Command, Direct, Mpg, Unpack, SkipWords }
    private VifState _state = VifState.Command;
    private int _wordsRemaining;
    private int _mpgAddrBytes;
    private int _unpackAddrBytes;
    private int _unpackVn;
    private int _unpackVl;
    private bool _unpackUnsigned;
    private bool _unpackFlg;
    private int _unpackNum;
    private int _unpackElemIdx;
    private int _unpackWordBuffer;
    private readonly uint[] _unpackWords = new uint[4];
    private int _unpackWordCount;

    public long PacketsProcessed { get; private set; }
    public long DirectQwordsSent { get; private set; }
    public long UnpackCount { get; private set; }
    public long MicroCalls { get; private set; }

    public VifUnit(int unitIndex, byte[] vuCode, byte[] vuData, VuUnits vu, Gif gif)
    {
        _unitIndex = unitIndex;
        _vuCode = vuCode;
        _vuData = vuData;
        _vu = vu;
        _gif = gif;
    }

    public void Reset()
    {
        Stat = Fbrst = Err = Mark = Cycle = Mode = Mask = Base = Offset = Top = Itop = Itops = 0;
        Array.Clear(Row);
        Array.Clear(Col);
        _state = VifState.Command;
        _wordsRemaining = 0;
        PacketsProcessed = DirectQwordsSent = UnpackCount = MicroCalls = 0;
    }

    public uint ReadRegister(uint physAddr)
    {
        return (physAddr & 0xFF) switch
        {
            0x00 => Stat,
            0x10 => Fbrst,
            0x20 => Err,
            0x30 => Mark,
            0x40 => Cycle,
            0x50 => Mode,
            0x80 => Base,
            0x90 => Offset,
            0xB0 => Top,
            0xD0 => Itop,
            _ => 0,
        };
    }

    public void WriteRegister(uint physAddr, uint value)
    {
        switch (physAddr & 0xFF)
        {
            case 0x10:
                Fbrst = value;
                if ((value & 1) != 0) Reset();
                break;
            case 0x20: Err = value; break;
            case 0x30: Mark = value; break;
        }
    }

    public void WriteQword(ulong lo, ulong hi)
    {
        if (_state == VifState.Direct && _wordsRemaining >= 4)
        {
            _gif.WriteQword(lo, hi);
            DirectQwordsSent++;
            _wordsRemaining -= 4;
            if (_wordsRemaining <= 0) _state = VifState.Command;
            return;
        }

        WriteWord((uint)(lo & 0xFFFFFFFF));
        WriteWord((uint)(lo >> 32));
        WriteWord((uint)(hi & 0xFFFFFFFF));
        WriteWord((uint)(hi >> 32));
    }

    private ulong _directLo;
    private bool _directHasLo;

    public void WriteWord(uint word)
    {
        switch (_state)
        {
            case VifState.SkipWords:
                _wordsRemaining--;
                if (_wordsRemaining <= 0) _state = VifState.Command;
                return;

            case VifState.Direct:
                if (!_directHasLo)
                {
                    _directLo = word;
                    _directHasLo = true;
                }
                else
                {
                    // Buffer pairs into 64-bit -> 128-bit for GIF
                    _directBuffer[_directBufIdx++] = _directLo | ((ulong)word << 32);
                    _directHasLo = false;
                    if (_directBufIdx == 2)
                    {
                        _gif.WriteQword(_directBuffer[0], _directBuffer[1]);
                        DirectQwordsSent++;
                        _directBufIdx = 0;
                    }
                }
                _wordsRemaining--;
                if (_wordsRemaining <= 0)
                {
                    _directHasLo = false;
                    _directBufIdx = 0;
                    _state = VifState.Command;
                }
                return;

            case VifState.Mpg:
                if (_mpgAddrBytes + 4 <= _vuCode.Length)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(_vuCode.AsSpan(_mpgAddrBytes, 4), word);
                }
                _mpgAddrBytes = (_mpgAddrBytes + 4) % _vuCode.Length;
                _wordsRemaining--;
                if (_wordsRemaining <= 0) _state = VifState.Command;
                return;

            case VifState.Unpack:
                ProcessUnpackWord(word);
                return;
        }

        // Command state
        uint cmd = (word >> 24) & 0x7F;
        uint imm = word & 0xFFFF;
        uint num = (word >> 16) & 0xFF;
        PacketsProcessed++;

        if ((cmd & 0x60) == 0x60) // UNPACK
        {
            BeginUnpack(cmd, (int)num, (int)imm);
            return;
        }

        switch (cmd)
        {
            case 0x00: break; // NOP
            case 0x01: Cycle = imm; break; // STCYCL
            case 0x02: Offset = imm & 0x3FF; break; // OFFSET
            case 0x03: Base = imm & 0x3FF; Top = Base; break; // BASE
            case 0x04: Itops = imm & 0x3FF; break; // ITOP
            case 0x05: Mode = imm & 0x3; break; // STMOD
            case 0x06: break; // MSKPATH3
            case 0x07: Mark = imm; break; // MARK
            case 0x10: case 0x11: case 0x13: break; // FLUSHE / FLUSH / FLUSHA
            case 0x14: case 0x15: case 0x17: // MSCAL / MSCALF / MSCNT
                Itop = Itops;
                Top = Base + Offset;
                MicroCalls++;
                if (_unitIndex == 1)
                {
                    uint pc = cmd == 0x17 ? _vu.LastVu1Pc : (imm * 8u);
                    _vu.ExecuteVu1MicroProgram(pc, _vuCode, _vuData, _gif, Itop);
                }
                break;
            case 0x20: _wordsRemaining = 1; _state = VifState.SkipWords; break; // STMASK
            case 0x30: _wordsRemaining = 4; _state = VifState.SkipWords; break; // STROW
            case 0x31: _wordsRemaining = 4; _state = VifState.SkipWords; break; // STCOL
            case 0x4A: // MPG
            {
                int qwords = num == 0 ? 256 : (int)num;
                _mpgAddrBytes = (int)((imm * 8) % (uint)_vuCode.Length);
                _wordsRemaining = qwords * 2;
                _state = VifState.Mpg;
                break;
            }
            case 0x50: // DIRECT
            case 0x51: // DIRECTHL
            {
                int qwc = imm == 0 ? 65536 : (int)imm;
                _wordsRemaining = qwc * 4;
                _directHasLo = false;
                _directBufIdx = 0;
                _state = _wordsRemaining > 0 ? VifState.Direct : VifState.Command;
                break;
            }
        }
    }

    private readonly ulong[] _directBuffer = new ulong[2];
    private int _directBufIdx;

    private void BeginUnpack(uint cmd, int num, int imm)
    {
        UnpackCount++;
        _unpackVn = (int)((cmd >> 2) & 0x3); // 0=S, 1=V2, 2=V3, 3=V4
        _unpackVl = (int)(cmd & 0x3);        // 0=32, 1=16, 2=8, 3=5-5-5-1
        _unpackUnsigned = ((cmd >> 4) & 1) != 0;
        _unpackFlg = ((imm >> 15) & 1) != 0;
        int addrQwc = imm & 0x3FF;
        if (_unpackFlg && _unitIndex == 1) addrQwc += (int)Top;
        _unpackAddrBytes = (addrQwc * 16) % _vuData.Length;

        _unpackNum = num == 0 ? 256 : num;
        _unpackElemIdx = 0;
        _unpackWordCount = 0;

        int components = _unpackVn + 1;
        int bitWidth = _unpackVl switch { 0 => 32, 1 => 16, 2 => 8, _ => 16 };
        int totalBits = _unpackNum * components * bitWidth;
        if (_unpackVn == 3 && _unpackVl == 3) totalBits = _unpackNum * 16; // V4-5
        _wordsRemaining = (totalBits + 31) / 32;
        _state = _wordsRemaining > 0 ? VifState.Unpack : VifState.Command;
        _unpackWordBuffer = 0;
    }

    private void ProcessUnpackWord(uint word)
    {
        _wordsRemaining--;
        int components = _unpackVn + 1;

        if (_unpackVl == 0) // 32-bit per component
        {
            _unpackWords[_unpackWordCount++] = word;
            if (_unpackWordCount == components)
            {
                WriteVuQwordFromComponents(components);
                _unpackWordCount = 0;
            }
        }
        else if (_unpackVl == 1) // 16-bit per component (2 per word)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_unpackElemIdx >= _unpackNum) break;
                ushort raw16 = (ushort)((word >> (i * 16)) & 0xFFFF);
                uint val = _unpackUnsigned ? raw16 : (uint)(short)raw16;
                _unpackWords[_unpackWordCount++] = val;
                if (_unpackWordCount == components)
                {
                    WriteVuQwordFromComponents(components);
                    _unpackWordCount = 0;
                }
            }
        }
        else if (_unpackVl == 2) // 8-bit per component (4 per word)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_unpackElemIdx >= _unpackNum) break;
                byte raw8 = (byte)((word >> (i * 8)) & 0xFF);
                uint val = _unpackUnsigned ? raw8 : (uint)(sbyte)raw8;
                _unpackWords[_unpackWordCount++] = val;
                if (_unpackWordCount == components)
                {
                    WriteVuQwordFromComponents(components);
                    _unpackWordCount = 0;
                }
            }
        }
        else // V4-5 (RGBA5551 -> 4x 32-bit)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_unpackElemIdx >= _unpackNum) break;
                ushort p = (ushort)((word >> (i * 16)) & 0xFFFF);
                _unpackWords[0] = (uint)((p & 0x1F) << 3);
                _unpackWords[1] = (uint)(((p >> 5) & 0x1F) << 3);
                _unpackWords[2] = (uint)(((p >> 10) & 0x1F) << 3);
                _unpackWords[3] = (uint)(((p >> 15) & 1) << 7);
                WriteVuQwordFromComponents(4);
            }
        }

        _unpackWordBuffer++;
        if (_wordsRemaining <= 0) _state = VifState.Command;
    }

    private void WriteVuQwordFromComponents(int components)
    {
        if (_unpackAddrBytes + 16 <= _vuData.Length)
        {
            uint x = _unpackWords[0];
            uint y = components >= 2 ? _unpackWords[1] : x;
            uint z = components >= 3 ? _unpackWords[2] : x;
            uint w = components >= 4 ? _unpackWords[3] : (components == 1 ? x : 0x3F800000u);
            BinaryPrimitives.WriteUInt32LittleEndian(_vuData.AsSpan(_unpackAddrBytes, 4), x);
            BinaryPrimitives.WriteUInt32LittleEndian(_vuData.AsSpan(_unpackAddrBytes + 4, 4), y);
            BinaryPrimitives.WriteUInt32LittleEndian(_vuData.AsSpan(_unpackAddrBytes + 8, 4), z);
            BinaryPrimitives.WriteUInt32LittleEndian(_vuData.AsSpan(_unpackAddrBytes + 12, 4), w);
        }
        _unpackAddrBytes = (_unpackAddrBytes + 16) % _vuData.Length;
        _unpackElemIdx++;
    }
}
