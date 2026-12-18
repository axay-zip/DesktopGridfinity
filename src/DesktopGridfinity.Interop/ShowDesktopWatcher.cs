using System.Windows.Threading;

namespace DesktopGridfinity.Interop;

/// <summary>
/// One shared listener for "the active window changed". Show Desktop (Win+D) makes the desktop the active window
/// and raises it over every app; when that happens, and when an app comes forward again, every pinned panel is
/// placed directly above the desktop once more. Runs on the UI thread that registered the windows.
/// </summary>
internal static class ShowDesktopWatcher
{
    private static readonly Dictionary<IntPtr, Func<bool>> Pinned = new();
    private static NativeMethods.WinEventDelegate? _callback; // kept alive while the hook exists
    private static IntPtr _hook;
    private static DispatcherTimer? _settle;

    public static void Register(IntPtr hwnd, Func<bool> shouldPinToBottom)
    {
        Pinned[hwnd] = shouldPinToBottom;
        if (_hook != IntPtr.Zero)
            return;

        _callback = OnForegroundChanged;
        _hook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _callback, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
    }

    public static void Unregister(IntPtr hwnd)
    {
        Pinned.Remove(hwnd);
        if (Pinned.Count > 0 || _hook == IntPtr.Zero)
            return;

        NativeMethods.UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
        _callback = null;
        _settle?.Stop();
    }

    private static void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint thread, uint time)
    {
        RepinAll();

        // Explorer can finish raising or lowering the desktop just after it reports the change: look once more
        // when things have settled.
        if (_settle is null)
        {
            _settle = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
            _settle.Tick += (_, _) =>
            {
                _settle.Stop();
                RepinAll();
            };
        }
        _settle.Stop();
        _settle.Start();
    }

    private static void RepinAll()
    {
        foreach (var (hwnd, shouldPinToBottom) in Pinned.ToArray())
        {
            if (!NativeMethods.IsWindow(hwnd))
            {
                Pinned.Remove(hwnd);
                continue;
            }
            if (shouldPinToBottom())
                DesktopWindowPinningService.SendToBottom(hwnd);
        }
    }
}
