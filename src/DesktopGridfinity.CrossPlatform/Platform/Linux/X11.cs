using System.Runtime.InteropServices;

namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>The libX11 calls the app makes on its own Display connections (never Avalonia's).</summary>
internal static unsafe class X11
{
    private const string Lib = "libX11.so.6";

    public const int KeyPress = 2;
    public const int ClientMessage = 33;
    public const long SubstructureNotifyMask = 1L << 19;
    public const long SubstructureRedirectMask = 1L << 20;
    public const int GrabModeAsync = 1;
    public const uint LockMask = 1 << 1;
    public const uint Mod2Mask = 1 << 4; // NumLock on almost every keyboard map

    [DllImport(Lib)] public static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport(Lib)] public static extern int XCloseDisplay(IntPtr display);
    [DllImport(Lib)] public static extern IntPtr XDefaultRootWindow(IntPtr display);
    [DllImport(Lib)] public static extern IntPtr XInternAtom(IntPtr display, string name, [MarshalAs(UnmanagedType.Bool)] bool onlyIfExists);
    [DllImport(Lib)] public static extern int XSendEvent(IntPtr display, IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool propagate, IntPtr eventMask, ref XEvent ev);
    [DllImport(Lib)] public static extern int XFlush(IntPtr display);
    [DllImport(Lib)] public static extern int XSync(IntPtr display, [MarshalAs(UnmanagedType.Bool)] bool discard);
    [DllImport(Lib)] public static extern byte XKeysymToKeycode(IntPtr display, IntPtr keysym);
    [DllImport(Lib)] public static extern int XGrabKey(IntPtr display, int keycode, uint modifiers, IntPtr grabWindow, [MarshalAs(UnmanagedType.Bool)] bool ownerEvents, int pointerMode, int keyboardMode);
    [DllImport(Lib)] public static extern int XUngrabKey(IntPtr display, int keycode, uint modifiers, IntPtr grabWindow);
    [DllImport(Lib)] public static extern int XPending(IntPtr display);
    [DllImport(Lib)] public static extern int XNextEvent(IntPtr display, out XEvent ev);
    [DllImport(Lib)] public static extern IntPtr XSetErrorHandler(IntPtr handler);
}

/// <summary>The XEvent union (192 bytes on 64-bit). Only the fields the app reads or writes are mapped.</summary>
[StructLayout(LayoutKind.Explicit, Size = 192)]
internal struct XEvent
{
    [FieldOffset(0)] public int Type;
    [FieldOffset(16)] public int SendEvent;
    [FieldOffset(24)] public IntPtr Display;
    [FieldOffset(32)] public IntPtr Window;

    // XClientMessageEvent
    [FieldOffset(40)] public IntPtr MessageType;
    [FieldOffset(48)] public int Format;
    [FieldOffset(56)] public IntPtr Data0;
    [FieldOffset(64)] public IntPtr Data1;
    [FieldOffset(72)] public IntPtr Data2;
    [FieldOffset(80)] public IntPtr Data3;
    [FieldOffset(88)] public IntPtr Data4;

    // XKeyEvent
    [FieldOffset(80)] public uint KeyState;
    [FieldOffset(84)] public uint KeyCode;
}
