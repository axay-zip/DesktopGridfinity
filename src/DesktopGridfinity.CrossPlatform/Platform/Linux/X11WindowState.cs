namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>
/// Asks the window manager (EWMH) to keep a window below others, on every workspace and out of the taskbar and pager.
/// Under Wayland this reaches XWayland windows only, and compositors may ignore it.
/// </summary>
internal static class X11WindowState
{
    private const int NetWmStateAdd = 1;
    private const int SourceApplication = 1;

    public static bool PinToDesktop(IntPtr xid)
    {
        var display = X11.XOpenDisplay(IntPtr.Zero);
        if (display == IntPtr.Zero) return false;
        try
        {
            var root = X11.XDefaultRootWindow(display);
            var state = X11.XInternAtom(display, "_NET_WM_STATE", false);
            Send(display, root, xid, state, "_NET_WM_STATE_BELOW", "_NET_WM_STATE_STICKY");
            Send(display, root, xid, state, "_NET_WM_STATE_SKIP_TASKBAR", "_NET_WM_STATE_SKIP_PAGER");
            X11.XFlush(display);
            return true;
        }
        finally
        {
            X11.XCloseDisplay(display);
        }
    }

    private static void Send(IntPtr display, IntPtr root, IntPtr xid, IntPtr stateAtom, string first, string second)
    {
        var ev = new XEvent
        {
            Type = X11.ClientMessage,
            SendEvent = 1,
            Display = display,
            Window = xid,
            MessageType = stateAtom,
            Format = 32,
            Data0 = NetWmStateAdd,
            Data1 = X11.XInternAtom(display, first, false),
            Data2 = X11.XInternAtom(display, second, false),
            Data3 = SourceApplication
        };
        X11.XSendEvent(display, root, false, (IntPtr)(X11.SubstructureRedirectMask | X11.SubstructureNotifyMask), ref ev);
    }
}
