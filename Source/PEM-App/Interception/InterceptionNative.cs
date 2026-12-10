using System;
using System.Runtime.InteropServices;

namespace CodKbmBridge.Interception;

internal static class InterceptionNative
{
    public const int INTERCEPTION_MAX_KEYBOARD = 10;
    public const int INTERCEPTION_MAX_MOUSE    = 10;
    public const int INTERCEPTION_MAX_DEVICE   = INTERCEPTION_MAX_KEYBOARD + INTERCEPTION_MAX_MOUSE;

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyStroke
    {
        public ushort code;
        public ushort state;
        public uint   information;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseStroke
    {
        public ushort state;
        public ushort flags;
        public short  rolling;
        public int    x;
        public int    y;
        public uint   information;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    public struct Stroke
    {
        [FieldOffset(0)] public KeyStroke   key;
        [FieldOffset(0)] public MouseStroke mouse;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int Predicate(int device);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr interception_create_context();

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void interception_destroy_context(IntPtr ctx);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void interception_set_filter(IntPtr ctx, Predicate predicate, ushort filter);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int interception_wait(IntPtr ctx);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int interception_wait_with_timeout(IntPtr ctx, uint ms);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int interception_receive(IntPtr ctx, int device, ref Stroke stroke, uint n);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int interception_send(IntPtr ctx, int device, ref Stroke stroke, uint n);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int interception_is_keyboard(int device);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int interception_is_mouse(int device);

    [DllImport("interception.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern uint interception_get_hardware_id(
        IntPtr ctx, int device,
        [MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder buffer, uint buffer_size);

    // keyboard filters
    public const ushort F_KEY_ALL          = 0xFFFF;
    public const ushort KEY_DOWN           = 0x00;
    public const ushort KEY_UP             = 0x01;
    public const ushort KEY_E0             = 0x02;
    public const ushort KEY_E1             = 0x04;

    // mouse filters
    public const ushort F_MOUSE_ALL        = 0xFFFF;
    public const ushort MOUSE_LEFT_DOWN    = 0x001;
    public const ushort MOUSE_LEFT_UP      = 0x002;
    public const ushort MOUSE_RIGHT_DOWN   = 0x004;
    public const ushort MOUSE_RIGHT_UP     = 0x008;
    public const ushort MOUSE_MIDDLE_DOWN  = 0x010;
    public const ushort MOUSE_MIDDLE_UP    = 0x020;
    public const ushort MOUSE_BUTTON_4_DOWN = 0x040;
    public const ushort MOUSE_BUTTON_4_UP   = 0x080;
    public const ushort MOUSE_BUTTON_5_DOWN = 0x100;
    public const ushort MOUSE_BUTTON_5_UP   = 0x200;
    public const ushort MOUSE_WHEEL        = 0x400;
    public const ushort MOUSE_HWHEEL       = 0x800;
    public const ushort MOUSE_MOVE_RELATIVE = 0x00;
    public const ushort MOUSE_MOVE_ABSOLUTE = 0x01;
}
