using System.Runtime.InteropServices;

namespace PCS5.Core.Libretro;

/// <summary>
/// In-process loader/host for a libretro core DLL (Windows).
/// LRPS2 (pcsx2_libretro.dll) is GPLv3; this class only P/Invokes the public
/// libretro C ABI and does not copy PCSX2 source code.
///
/// Threading: NOT thread-safe. All retro_* calls must be made from the single
/// emulator thread that owns the core instance.
/// </summary>
public sealed class LibretroCore : IDisposable
{
    private IntPtr _handle;
    private bool _disposed;

    public string DllPath { get; }
    public string LibraryName { get; }
    public string LibraryVersion { get; }

    // Core function delegates required by the host (Task 3+).
    public retro_init_t retro_init { get; }
    public retro_deinit_t retro_deinit { get; }
    public retro_api_version_t retro_api_version { get; }
    public retro_get_system_info_t retro_get_system_info { get; }
    public retro_get_system_av_info_t retro_get_system_av_info { get; }
    public retro_set_environment_t retro_set_environment { get; }
    public retro_set_video_refresh_t retro_set_video_refresh { get; }
    public retro_set_audio_sample_t retro_set_audio_sample { get; }
    public retro_set_audio_sample_batch_t retro_set_audio_sample_batch { get; }
    public retro_set_input_poll_t retro_set_input_poll { get; }
    public retro_set_input_state_t retro_set_input_state { get; }
    public retro_load_game_t retro_load_game { get; }
    public retro_unload_game_t retro_unload_game { get; }
    public retro_run_t retro_run { get; }
    public retro_reset_t retro_reset { get; }
    public retro_serialize_size_t retro_serialize_size { get; }
    public retro_serialize_t retro_serialize { get; }
    public retro_unserialize_t retro_unserialize { get; }

    public LibretroCore(string dllPath)
    {
        if (string.IsNullOrWhiteSpace(dllPath))
            throw new ArgumentException("DLL path is required.", nameof(dllPath));

        DllPath = Path.GetFullPath(dllPath);
        if (!File.Exists(DllPath))
            throw new FileNotFoundException($"Libretro core DLL not found: {DllPath}", DllPath);

        _handle = NativeLibrary.Load(DllPath);
        if (_handle == IntPtr.Zero)
            throw new InvalidOperationException($"NativeLibrary.Load returned a null handle for '{DllPath}'.");

        try
        {
            retro_init = GetDelegate<retro_init_t>("retro_init");
            retro_deinit = GetDelegate<retro_deinit_t>("retro_deinit");
            retro_api_version = GetDelegate<retro_api_version_t>("retro_api_version");
            retro_get_system_info = GetDelegate<retro_get_system_info_t>("retro_get_system_info");
            retro_get_system_av_info = GetDelegate<retro_get_system_av_info_t>("retro_get_system_av_info");
            retro_set_environment = GetDelegate<retro_set_environment_t>("retro_set_environment");
            retro_set_video_refresh = GetDelegate<retro_set_video_refresh_t>("retro_set_video_refresh");
            retro_set_audio_sample = GetDelegate<retro_set_audio_sample_t>("retro_set_audio_sample");
            retro_set_audio_sample_batch = GetDelegate<retro_set_audio_sample_batch_t>("retro_set_audio_sample_batch");
            retro_set_input_poll = GetDelegate<retro_set_input_poll_t>("retro_set_input_poll");
            retro_set_input_state = GetDelegate<retro_set_input_state_t>("retro_set_input_state");
            retro_load_game = GetDelegate<retro_load_game_t>("retro_load_game");
            retro_unload_game = GetDelegate<retro_unload_game_t>("retro_unload_game");
            retro_run = GetDelegate<retro_run_t>("retro_run");
            retro_reset = GetDelegate<retro_reset_t>("retro_reset");
            retro_serialize_size = GetDelegate<retro_serialize_size_t>("retro_serialize_size");
            retro_serialize = GetDelegate<retro_serialize_t>("retro_serialize");
            retro_unserialize = GetDelegate<retro_unserialize_t>("retro_unserialize");

            uint apiVersion = retro_api_version();
            if (apiVersion != LibretroNative.RETRO_API_VERSION)
            {
                throw new InvalidOperationException(
                    $"Unsupported libretro API version {apiVersion} (expected {LibretroNative.RETRO_API_VERSION}).");
            }

            retro_system_info info = GetSystemInfo();
            LibraryName = Marshal.PtrToStringAnsi(info.library_name) ?? string.Empty;
            LibraryVersion = Marshal.PtrToStringAnsi(info.library_version) ?? string.Empty;
        }
        catch
        {
            NativeLibrary.Free(_handle);
            _handle = IntPtr.Zero;
            throw;
        }
    }

    public retro_system_info GetSystemInfo()
    {
        var info = new retro_system_info();
        retro_get_system_info(ref info);
        return info;
    }

    /// <summary>
    /// Loads the core, validates API version, and reports system info without calling retro_init().
    /// Intended for --core-selftest / diagnostics when the DLL is present.
    /// </summary>
    public static (bool ok, string message) SelfTest(string? dllPath = null)
    {
        string path = dllPath ?? GetDefaultDllPath();
        if (!File.Exists(path))
            return (false, $"LRPS2 DLL not found at '{path}'. Run scripts/fetch-lrps2.ps1 to download it.");

        try
        {
            using var core = new LibretroCore(path);
            var info = core.GetSystemInfo();
            string name = Marshal.PtrToStringAnsi(info.library_name) ?? string.Empty;
            string version = Marshal.PtrToStringAnsi(info.library_version) ?? string.Empty;
            string extensions = Marshal.PtrToStringAnsi(info.valid_extensions) ?? string.Empty;
            string msg =
                $"LRPS2 core loaded: name='{name}' version='{version}' " +
                $"api={LibretroNative.RETRO_API_VERSION} extensions='{extensions}' " +
                $"need_fullpath={info.need_fullpath} block_extract={info.block_extract} path='{core.DllPath}'";
            Console.WriteLine(msg);
            return (true, msg);
        }
        catch (Exception ex)
        {
            string msg = $"LRPS2 core selftest failed: {ex.Message}";
            Console.WriteLine(msg);
            return (false, msg);
        }
    }

    public static string GetDefaultDllPath()
    {
        // Expected location: <app>/native/win-x64/pcsx2_libretro.dll (shipped alongside app)
        // or pcs5-core/native/win-x64/pcsx2_libretro.dll in repo layout.
        string baseDir = AppContext.BaseDirectory;
        string besideApp = Path.Combine(baseDir, "native", "win-x64", "pcsx2_libretro.dll");
        if (File.Exists(besideApp)) return besideApp;

        // Walk up from base dir to find repo-style location.
        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 8 && dir != null; i++)
        {
            string candidate = Path.Combine(dir.FullName, "pcs5-core", "native", "win-x64", "pcsx2_libretro.dll");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        return besideApp; // default (may not exist; caller reports)
    }

    private T GetDelegate<T>(string exportName) where T : Delegate
    {
        IntPtr ptr = NativeLibrary.GetExport(_handle, exportName);
        return Marshal.GetDelegateForFunctionPointer<T>(ptr);
    }

    /// <summary>
    /// Frees the native library handle. The owner MUST call retro_deinit() before
    /// disposing this instance when the core has been initialized.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_handle != IntPtr.Zero)
        {
            NativeLibrary.Free(_handle);
            _handle = IntPtr.Zero;
        }
    }
}
