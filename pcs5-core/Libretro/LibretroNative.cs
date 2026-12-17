using System.Runtime.InteropServices;

namespace PCS5.Core.Libretro;

// P/Invoke surface for the libretro API (RETRO_API_VERSION 1).
// LRPS2 (pcsx2_libretro.dll) is GPLv3; this file contains only the libretro C ABI
// definitions required to host the core in-process. No PCSX2 source is copied here.

public static class LibretroNative
{
    public const uint RETRO_API_VERSION = 1;

    public const uint RETRO_ENVIRONMENT_GET_CAN_DUPE = 3;
    public const uint RETRO_ENVIRONMENT_GET_SYSTEM_DIRECTORY = 9;
    public const uint RETRO_ENVIRONMENT_SET_PIXEL_FORMAT = 10;
    public const uint RETRO_ENVIRONMENT_SET_HW_RENDER = 14;
    public const uint RETRO_ENVIRONMENT_GET_VARIABLE = 15;
    public const uint RETRO_ENVIRONMENT_GET_RUMBLE_INTERFACE = 23;
    public const uint RETRO_ENVIRONMENT_GET_LOG_INTERFACE = 27;
    public const uint RETRO_ENVIRONMENT_GET_SAVE_DIRECTORY = 31;
    public const uint RETRO_ENVIRONMENT_GET_PREFERRED_HW_RENDER = 56;

    public const uint RETRO_HW_CONTEXT_NONE = 0;
    public const uint RETRO_HW_CONTEXT_OPENGL = 1;
    public const uint RETRO_HW_CONTEXT_OPENGLES2 = 2;
    public const uint RETRO_HW_CONTEXT_OPENGL_CORE = 3;
    public const uint RETRO_HW_CONTEXT_OPENGLES3 = 4;
    public const uint RETRO_HW_CONTEXT_VULKAN = 6;
    public const uint RETRO_HW_CONTEXT_D3D11 = 7;

    public static readonly IntPtr RETRO_HW_FRAME_BUFFER_VALID = new(-1);

    public const int RETRO_RUMBLE_STRONG = 0;
    public const int RETRO_RUMBLE_WEAK = 1;

    public const int RETRO_PIXEL_FORMAT_XRGB8888 = 1;

    public const uint RETRO_DEVICE_JOYPAD = 1;
    public const uint RETRO_DEVICE_ANALOG = 5;

    public const uint RETRO_DEVICE_ID_JOYPAD_B = 0;
    public const uint RETRO_DEVICE_ID_JOYPAD_Y = 1;
    public const uint RETRO_DEVICE_ID_JOYPAD_SELECT = 2;
    public const uint RETRO_DEVICE_ID_JOYPAD_START = 3;
    public const uint RETRO_DEVICE_ID_JOYPAD_UP = 4;
    public const uint RETRO_DEVICE_ID_JOYPAD_DOWN = 5;
    public const uint RETRO_DEVICE_ID_JOYPAD_LEFT = 6;
    public const uint RETRO_DEVICE_ID_JOYPAD_RIGHT = 7;
    public const uint RETRO_DEVICE_ID_JOYPAD_A = 8;
    public const uint RETRO_DEVICE_ID_JOYPAD_X = 9;
    public const uint RETRO_DEVICE_ID_JOYPAD_L = 10;
    public const uint RETRO_DEVICE_ID_JOYPAD_R = 11;
    public const uint RETRO_DEVICE_ID_JOYPAD_L2 = 12;
    public const uint RETRO_DEVICE_ID_JOYPAD_R2 = 13;
    public const uint RETRO_DEVICE_ID_JOYPAD_L3 = 14;
    public const uint RETRO_DEVICE_ID_JOYPAD_R3 = 15;

    // Analog device indices (used when device==RETRO_DEVICE_ANALOG in InputStateCallback)
    public const uint RETRO_DEVICE_INDEX_ANALOG_LEFT = 0;   // left stick (X/Y)
    public const uint RETRO_DEVICE_INDEX_ANALOG_RIGHT = 1;  // right stick (X/Y)
    public const uint RETRO_DEVICE_INDEX_ANALOG_BUTTON = 2; // analog buttons (id maps to JOYPAD button IDs 0-15)
    public const uint RETRO_DEVICE_ID_ANALOG_X = 0;         // left stick X
    public const uint RETRO_DEVICE_ID_ANALOG_Y = 1;         // left stick Y

    public const int RETRO_LOG_DEBUG = 0;
    public const int RETRO_LOG_INFO = 1;
    public const int RETRO_LOG_WARN = 2;
    public const int RETRO_LOG_ERROR = 3;
}

[StructLayout(LayoutKind.Sequential)]
public struct retro_variable
{
    public IntPtr key;
    public IntPtr value;
}

[StructLayout(LayoutKind.Sequential)]
public struct retro_system_info
{
    public IntPtr library_name;
    public IntPtr library_version;
    public IntPtr valid_extensions;
    [MarshalAs(UnmanagedType.I1)] public bool need_fullpath;
    [MarshalAs(UnmanagedType.I1)] public bool block_extract;
}

[StructLayout(LayoutKind.Sequential)]
public struct retro_game_geometry
{
    public uint base_width;
    public uint base_height;
    public uint max_width;
    public uint max_height;
    public float aspect_ratio;
}

[StructLayout(LayoutKind.Sequential)]
public struct retro_system_timing
{
    public double fps;
    public double sample_rate;
}

[StructLayout(LayoutKind.Sequential)]
public struct retro_system_av_info
{
    public retro_game_geometry geometry;
    public retro_system_timing timing;
}

[StructLayout(LayoutKind.Sequential)]
public struct retro_game_info
{
    public IntPtr path;
    public IntPtr data;
    public nuint size;
    public IntPtr meta;
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool retro_environment_t(uint cmd, IntPtr data);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_video_refresh_t(IntPtr data, uint width, uint height, nuint pitch);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_audio_sample_t(short left, short right);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate nuint retro_audio_sample_batch_t(IntPtr data, nuint frames);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_input_poll_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate short retro_input_state_t(uint port, uint device, uint index, uint id);

// x64-safe varargs capture: libretro calls as log(level, fmt, ...). On x64 Windows
// the first 4 args are in registers (RCX, RDX, R8, R9) and caller cleans stack (Cdecl),
// so reading extra fixed args is safe and lets us recover "%s" message pointers.
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_log_printf_t(int level, IntPtr fmt, IntPtr arg3, IntPtr arg4, IntPtr arg5, IntPtr arg6);

[StructLayout(LayoutKind.Sequential)]
public struct retro_log_callback
{
    public IntPtr log;
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_hw_context_reset_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate nuint retro_hw_get_current_framebuffer_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate IntPtr retro_hw_get_proc_address_t([MarshalAs(UnmanagedType.LPStr)] string sym);

[StructLayout(LayoutKind.Sequential)]
public struct retro_hw_render_callback
{
    public uint context_type;
    public IntPtr context_reset;
    public IntPtr get_current_framebuffer;
    public IntPtr get_proc_address;
    [MarshalAs(UnmanagedType.I1)] public bool depth;
    [MarshalAs(UnmanagedType.I1)] public bool stencil;
    [MarshalAs(UnmanagedType.I1)] public bool bottom_left_origin;
    public uint version_major;
    public uint version_minor;
    [MarshalAs(UnmanagedType.I1)] public bool cache_context;
    public IntPtr context_destroy;
    [MarshalAs(UnmanagedType.I1)] public bool debug_context;
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool retro_set_rumble_state_t(uint port, int effect, ushort strength);

[StructLayout(LayoutKind.Sequential)]
public struct retro_rumble_interface
{
    public IntPtr set_rumble_state;
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_init_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_deinit_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate uint retro_api_version_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_get_system_info_t(ref retro_system_info info);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_get_system_av_info_t(out retro_system_av_info info);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_set_environment_t(retro_environment_t cb);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_set_video_refresh_t(retro_video_refresh_t cb);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_set_audio_sample_t(retro_audio_sample_t cb);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_set_audio_sample_batch_t(retro_audio_sample_batch_t cb);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_set_input_poll_t(retro_input_poll_t cb);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_set_input_state_t(retro_input_state_t cb);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool retro_load_game_t(ref retro_game_info game);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_unload_game_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_run_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void retro_reset_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate nuint retro_serialize_size_t();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool retro_serialize_t(IntPtr data, nuint size);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool retro_unserialize_t(IntPtr data, nuint size);
