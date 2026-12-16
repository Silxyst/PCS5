// language: C#, file: pcs5-core/Hardware/Gif.cs, target: PCS5 Clean-Room PS2 Emulator
namespace PCS5.Core.Hardware;

public sealed class Gif
{
    private readonly GsRenderer _gs;

    private int _mode; // 0 = PACKED, 1 = REGLIST, 2 = IMAGE
    private int _nloopRemaining;
    private int _nreg;
    private int _regIndex;
    private ulong _regs;
    private bool _eop;
    private bool _inPacket;

    public long PacketsProcessed { get; private set; }

    public Gif(GsRenderer gs)
    {
        _gs = gs;
    }

    public void Reset()
    {
        _mode = 0;
        _nloopRemaining = 0;
        _nreg = 0;
        _regIndex = 0;
        _regs = 0;
        _eop = false;
        _inPacket = false;
        PacketsProcessed = 0;
    }

    public void WriteQword(ulong lo, ulong hi)
    {
        if (!_inPacket || _nloopRemaining == 0)
        {
            ParseTag(lo, hi);
            return;
        }

        switch (_mode)
        {
            case 0: // PACKED
                ProcessPackedQword(lo, hi);
                break;
            case 1: // REGLIST
                ProcessReglistQword(lo, hi);
                break;
            case 2: // IMAGE
                _gs.WriteImageQword(lo, hi);
                _nloopRemaining--;
                if (_nloopRemaining <= 0) _inPacket = false;
                break;
        }
    }

    private void ParseTag(ulong lo, ulong hi)
    {
        int nloop = (int)(lo & 0x7FFF);
        _eop = ((lo >> 15) & 1) != 0;
        bool pre = ((lo >> 46) & 1) != 0;
        ulong prim = (lo >> 47) & 0x7FF;
        _mode = (int)((lo >> 58) & 0x3);
        int rawNreg = (int)((lo >> 60) & 0xF);
        _nreg = rawNreg == 0 ? 16 : rawNreg; // PS2 GIF spec: 0 means 16 registers
        _regs = hi;
        _regIndex = 0;
        _nloopRemaining = nloop;
        PacketsProcessed++;

        if (pre && _mode == 0)
        {
            _gs.WriteInternalRegister(0x00, prim); // PRIM
        }

        _inPacket = _nloopRemaining > 0;
    }

    private byte GetRegAt(int idx) => (byte)((_regs >> ((idx & 0xF) * 4)) & 0xF);

    private void ProcessPackedQword(ulong lo, ulong hi)
    {
        byte reg = GetRegAt(_regIndex);
        switch (reg)
        {
            case 0x00: // PRIM
                _gs.WriteInternalRegister(0x00, lo & 0x7FF);
                break;
            case 0x01: // RGBAQ (packed 32-bit components -> 8-bit)
                uint r = (uint)(lo & 0xFF);
                uint g = (uint)((lo >> 32) & 0xFF);
                uint b = (uint)(hi & 0xFF);
                uint a = (uint)((hi >> 32) & 0xFF);
                ulong packedRgba = r | (g << 8) | (b << 16) | (a << 24) | ((lo >> 32) & 0);
                // Keep previous Q from ST if not overridden; default 1.0f in upper 32 bits
                ulong qBits = (_gs.Rgbaq >> 32) == 0 ? 0x3F800000UL : (_gs.Rgbaq >> 32);
                _gs.WriteInternalRegister(0x01, (packedRgba & 0xFFFFFFFF) | (qBits << 32));
                break;
            case 0x02: // ST + Q
                _gs.WriteInternalRegister(0x02, lo);
                ulong qVal = hi & 0xFFFFFFFF;
                _gs.Rgbaq = (_gs.Rgbaq & 0xFFFFFFFF) | (qVal << 32);
                break;
            case 0x03: // UV
                _gs.WriteInternalRegister(0x03, (lo & 0x3FFF) | (((lo >> 32) & 0x3FFF) << 16));
                break;
            case 0x04: // XYZF2
            case 0x05: // XYZ2
            {
                ulong x = lo & 0xFFFF;
                ulong y = (lo >> 32) & 0xFFFF;
                ulong z = reg == 0x04 ? ((hi >> 4) & 0xFFFFFF) : (hi & 0xFFFFFFFF);
                ulong f = reg == 0x04 ? ((hi >> 36) & 0xFF) : 0;
                bool adc = ((hi >> 47) & 1) != 0;
                byte targetReg = adc ? (byte)(reg == 0x04 ? 0x0C : 0x0D) : reg;
                ulong packed = x | (y << 16) | (z << 32) | (f << 56);
                _gs.WriteInternalRegister(targetReg, packed);
                break;
            }
            case 0x0E: // A+D (Address + Data)
                _gs.WriteInternalRegister((byte)(hi & 0xFF), lo);
                break;
            case 0x0F: // NOP
                break;
            default:
                _gs.WriteInternalRegister(reg, lo);
                break;
        }

        _regIndex++;
        if (_regIndex >= _nreg)
        {
            _regIndex = 0;
            _nloopRemaining--;
            if (_nloopRemaining <= 0) _inPacket = false;
        }
    }

    private void ProcessReglistQword(ulong lo, ulong hi)
    {
        for (int half = 0; half < 2; half++)
        {
            if (_nloopRemaining <= 0) break;
            ulong val = half == 0 ? lo : hi;
            byte reg = GetRegAt(_regIndex);
            if (reg != 0x0F)
                _gs.WriteInternalRegister(reg, val);

            _regIndex++;
            if (_regIndex >= _nreg)
            {
                _regIndex = 0;
                _nloopRemaining--;
            }
        }
        if (_nloopRemaining <= 0) _inPacket = false;
    }
}
