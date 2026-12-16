// language: C#, file: pcs5-core/Hardware/IopSifPad.cs, target: PCS5 Clean-Room PS2 Emulator
namespace PCS5.Core.Hardware;

public sealed class IopSifPad
{
    public ushort Pad1Buttons { get; private set; } = 0xFFFF;
    public byte Pad1Rx { get; private set; } = 128;
    public byte Pad1Ry { get; private set; } = 128;
    public byte Pad1Lx { get; private set; } = 128;
    public byte Pad1Ly { get; private set; } = 128;

    public uint MsCom;
    public uint SmCom;
    public uint MsFlg;
    public uint SmFlg = 0x20040; // IOP Ready + SIF Ready
    public uint SifCtrl;

    public void Reset()
    {
        Pad1Buttons = 0xFFFF;
        Pad1Rx = 128;
        Pad1Ry = 128;
        Pad1Lx = 128;
        Pad1Ly = 128;
        MsCom = 0;
        SmCom = 0;
        MsFlg = 0;
        SmFlg = 0x20040;
        SifCtrl = 0;
    }

    public void SetPadState(ushort activeHighPressedMask, byte lx, byte ly, byte rx, byte ry)
    {
        Pad1Buttons = (ushort)~activeHighPressedMask;
        Pad1Lx = lx;
        Pad1Ly = ly;
        Pad1Rx = rx;
        Pad1Ry = ry;
    }

    /// <summary>
    /// Formats a standard 32-byte PS2 PADMAN DualShock 2 state DMA packet.
    /// </summary>
    public void FillPadDmaStruct(Span<byte> buf)
    {
        if (buf.Length < 32) return;
        buf.Clear();
        buf[0] = 0x00; // ok = 0
        buf[1] = 0x79; // DualShock 2 analog mode (0x7 << 4 | 9 halfwords)
        buf[2] = (byte)(Pad1Buttons & 0xFF);
        buf[3] = (byte)(Pad1Buttons >> 8);
        buf[4] = Pad1Rx;
        buf[5] = Pad1Ry;
        buf[6] = Pad1Lx;
        buf[7] = Pad1Ly;
        buf[24] = 0x06; // State = Stable
        buf[28] = 0x01; // Connected
    }

    public uint ReadSifRegister(uint physAddr)
    {
        return (physAddr & 0xFF) switch
        {
            0x00 => MsCom,
            0x10 => SmCom,
            0x20 => MsFlg,
            0x30 => SmFlg,
            0x40 => SifCtrl,
            _ => 0,
        };
    }

    public void WriteSifRegister(uint physAddr, uint value)
    {
        switch (physAddr & 0xFF)
        {
            case 0x00: MsCom = value; break;
            case 0x10: SmCom = value; break;
            case 0x20: MsFlg |= value; break;
            case 0x30: SmFlg &= ~value; break;
            case 0x40: SifCtrl = value; break;
        }
    }
}
