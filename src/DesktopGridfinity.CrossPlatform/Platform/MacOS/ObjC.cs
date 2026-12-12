using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DesktopGridfinity.CrossPlatform.Platform.MacOS;

[StructLayout(LayoutKind.Sequential)]
internal struct CGSize(double width, double height)
{
    public double Width = width;
    public double Height = height;
}

[StructLayout(LayoutKind.Sequential)]
internal struct CGRect(double x, double y, double width, double height)
{
    public double X = x;
    public double Y = y;
    public double Width = width;
    public double Height = height;
}

/// <summary>
/// The few Objective-C runtime calls the app needs, as typed objc_msgSend overloads. objc_msgSend is not variadic,
/// so one P/Invoke signature per argument shape is correct on both x64 and arm64.
/// </summary>
[SupportedOSPlatform("macos")]
internal static class ObjC
{
    private const string Lib = "/usr/lib/libobjc.A.dylib";

    [DllImport(Lib)] public static extern IntPtr objc_getClass(string name);
    [DllImport(Lib)] public static extern IntPtr sel_registerName(string name);
    [DllImport(Lib)] public static extern IntPtr objc_autoreleasePoolPush();
    [DllImport(Lib)] public static extern void objc_autoreleasePoolPop(IntPtr pool);

    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, nuint arg, IntPtr arg2);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendVoid(IntPtr receiver, IntPtr selector, nint arg);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendVoid(IntPtr receiver, IntPtr selector, nuint arg);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendVoid(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool arg);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr SendRect(IntPtr receiver, IntPtr selector, ref CGRect rect, IntPtr context, IntPtr hints);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern nuint SendNUInt(IntPtr receiver, IntPtr selector);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern nint SendNInt(IntPtr receiver, IntPtr selector);

    public static IntPtr Class(string name) => objc_getClass(name);

    public static IntPtr Sel(string name) => sel_registerName(name);

    /// <summary>An autoreleased NSString.</summary>
    public static IntPtr NSString(string value)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(value);
        try { return Send(Class("NSString"), Sel("stringWithUTF8String:"), utf8); }
        finally { Marshal.FreeCoTaskMem(utf8); }
    }

    public static void Release(IntPtr obj)
    {
        if (obj != IntPtr.Zero) Send(obj, Sel("release"));
    }
}

[SupportedOSPlatform("macos")]
internal static class CoreGraphics
{
    private const string Lib = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    public const int DesktopIconWindowLevelKey = 18; // kCGDesktopIconWindowLevelKey

    [DllImport(Lib)] public static extern int CGWindowLevelForKey(int key);
}
