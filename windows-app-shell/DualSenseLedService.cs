// language: C#, file: windows-app-shell/DualSenseLedService.cs, target: Native Windows HID DualSense Lightbar RGB Controller (Theme Sync + Trophy Flash)
using System.Runtime.InteropServices;

namespace PCS5;

public sealed class DualSenseLedService
{
    private const ushort SonyVid = 0x054C;
    private const ushort DualSensePid = 0x0CE6;
    private const ushort DualSenseEdgePid = 0x0DF2;

    private static readonly Guid HidGuid = new("4D1E55B2-F16F-11CF-88CB-001111000030");

    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint GENERIC_READ = 0x80000000;
    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize, out uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite, out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetAttributes(IntPtr hidDeviceObject, ref HIDD_ATTRIBUTES attributes);

    private byte _lastR = 0, _lastG = 112, _lastB = 209;

    public object SetLightbarHex(string? hex)
    {
        (byte r, byte g, byte b) = ParseHexColor(hex);
        _lastR = r; _lastG = g; _lastB = b;
        int updated = SendUsbColorToDualSenseDevices(r, g, b);
        return new { ok = true, devicesUpdated = updated, r, g, b };
    }

    public void FlashTrophyGold()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                if (SendUsbColorToDualSenseDevices(255, 200, 40) == 0) return;
                await Task.Delay(350);
                SendUsbColorToDualSenseDevices(255, 255, 255);
                await Task.Delay(350);
                SendUsbColorToDualSenseDevices(255, 200, 40);
                await Task.Delay(900);
                SendUsbColorToDualSenseDevices(_lastR, _lastG, _lastB);
            }
            catch { }
        });
    }

    private static int SendUsbColorToDualSenseDevices(byte r, byte g, byte b)
    {
        int count = 0;
        Guid guid = HidGuid;
        IntPtr infoSet = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (infoSet == IntPtr.Zero || infoSet == new IntPtr(-1)) return 0;

        try
        {
            var ifData = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
            for (uint i = 0; SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref guid, i, ref ifData); i++)
            {
                SetupDiGetDeviceInterfaceDetail(infoSet, ref ifData, IntPtr.Zero, 0, out uint reqSize, IntPtr.Zero);
                if (reqSize == 0 || reqSize > 4096) continue;

                IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                try
                {
                    Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(infoSet, ref ifData, detailBuf, reqSize, out _, IntPtr.Zero))
                        continue;

                    string devPath = Marshal.PtrToStringUni(IntPtr.Add(detailBuf, 4)) ?? "";
                    if (string.IsNullOrEmpty(devPath)) continue;

                    IntPtr h = CreateFile(devPath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (h == IntPtr.Zero || h == new IntPtr(-1)) continue;

                    try
                    {
                        var attrs = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf<HIDD_ATTRIBUTES>() };
                        if (!HidD_GetAttributes(h, ref attrs)) continue;
                        if (attrs.VendorID != SonyVid || (attrs.ProductID != DualSensePid && attrs.ProductID != DualSenseEdgePid))
                            continue;

                        // Standard DualSense USB Output Report 0x02 (48 bytes) setting RGB Lightbar
                        byte[] report = new byte[48];
                        report[0] = 0x02;
                        report[1] = 0x00;
                        report[2] = 0x04; // Valid flag 2: Lightbar color
                        report[45] = r;
                        report[46] = g;
                        report[47] = b;

                        if (WriteFile(h, report, (uint)report.Length, out _, IntPtr.Zero))
                            count++;
                    }
                    finally
                    {
                        CloseHandle(h);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuf);
                }
            }
        }
        catch { }
        finally
        {
            SetupDiDestroyDeviceInfoList(infoSet);
        }
        return count;
    }

    private static (byte r, byte g, byte b) ParseHexColor(string? hex)
    {
        try
        {
            string s = (hex ?? "#58c4ff").Trim().TrimStart('#');
            if (s.Length == 6)
            {
                return (
                    Convert.ToByte(s[..2], 16),
                    Convert.ToByte(s[2..4], 16),
                    Convert.ToByte(s[4..6], 16)
                );
            }
        }
        catch { }
        return (88, 196, 255);
    }
}
