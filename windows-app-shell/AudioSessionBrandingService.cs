// language: C#, file: windows-app-shell/AudioSessionBrandingService.cs, target: Windows Core Audio (WASAPI) Volume Mixer Session Branding for PCS5
using System.Runtime.InteropServices;

namespace PCS5;

/// <summary>
/// Uses the official Windows Core Audio (WASAPI) IAudioSessionControl2 COM API to brand
/// the audio session of embedded PS2 / PS3 game processes in the Windows Volume Mixer
/// with the PCS5 display name and official PCS5 executable icon.
/// </summary>
public static class AudioSessionBrandingService
{
    private static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioSessionManager2 = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");

    /// <summary>
    /// Attempts to rebrand any active WASAPI audio session belonging to targetPid
    /// so Windows Volume Mixer shows "PCS5" and the official PCS5 icon.
    /// </summary>
    public static bool TryBrandProcessSession(int targetPid, string displayName, string iconExePath)
    {
        if (targetPid <= 0) return false;
        object? enumeratorObj = null;
        IMMDevice? device = null;
        object? mgrObj = null;
        IAudioSessionEnumerator? sessionEnum = null;

        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMMDeviceEnumerator);
            if (type == null) return false;
            enumeratorObj = Activator.CreateInstance(type);
            if (enumeratorObj is not IMMDeviceEnumerator enumerator) return false;

            // eRender (0), eMultimedia (1)
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null)
                return false;

            Guid iid = IidIAudioSessionManager2;
            // CLSCTX_ALL (23)
            if (device.Activate(ref iid, 23, IntPtr.Zero, out mgrObj) != 0 || mgrObj is not IAudioSessionManager2 mgr)
                return false;

            if (mgr.GetSessionEnumerator(out sessionEnum) != 0 || sessionEnum == null)
                return false;

            if (sessionEnum.GetCount(out int count) != 0 || count <= 0)
                return false;

            bool brandedAny = false;
            Guid ctx = Guid.Empty;
            string iconSpec = !string.IsNullOrWhiteSpace(iconExePath) ? $"{iconExePath},0" : "";

            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl2? ctrl = null;
                try
                {
                    if (sessionEnum.GetSession(i, out var rawCtrl) != 0 || rawCtrl == null)
                        continue;
                    ctrl = rawCtrl as IAudioSessionControl2;
                    if (ctrl == null) continue;

                    if (ctrl.GetProcessId(out uint pid) == 0 && pid == (uint)targetPid)
                    {
                        ctrl.SetDisplayName(displayName, ref ctx);
                        if (!string.IsNullOrEmpty(iconSpec))
                            ctrl.SetIconPath(iconSpec, ref ctx);
                        brandedAny = true;
                    }
                }
                catch { }
                finally
                {
                    if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                }
            }

            return brandedAny;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (sessionEnum != null) Marshal.ReleaseComObject(sessionEnum);
            if (mgrObj != null) Marshal.ReleaseComObject(mgrObj);
            if (device != null) Marshal.ReleaseComObject(device);
            if (enumeratorObj != null) Marshal.ReleaseComObject(enumeratorObj);
        }
    }

    /// <summary>
    /// Polls briefly after game launch so the audio session is branded as soon as the
    /// game opens its WASAPI/Cubeb audio stream.
    /// </summary>
    public static void BrandProcessSessionWithRetries(System.Diagnostics.Process proc, string displayName, string iconExePath)
    {
        _ = Task.Run(async () =>
        {
            int pid;
            try { pid = proc.Id; } catch { return; }

            for (int attempt = 0; attempt < 25; attempt++)
            {
                try { if (proc.HasExited) return; } catch { return; }
                bool ok = TryBrandProcessSession(pid, displayName, iconExePath);
                // Re-apply once more 2s later in case the audio backend recreates its stream after intro
                if (ok && attempt >= 4) return;
                await Task.Delay(ok ? 2000 : 700);
            }
        });
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr audioSessionGuid, uint streamFlags, out IntPtr sessionControl);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr audioSessionGuid, uint streamFlags, out IntPtr audioVolume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnum);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int sessionCount);
        [PreserveSig] int GetSession(int sessionCount, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string displayName);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid eventContext);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string iconPath);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid eventContext);
        [PreserveSig] int GetGroupingParam(out Guid groupingParam);
        [PreserveSig] int SetGroupingParam(ref Guid @override, ref Guid eventContext);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr newNotifications);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr newNotifications);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string retVal);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string retVal);
        [PreserveSig] int GetProcessId(out uint retVal);
    }
}
