using System.Windows.Threading;

namespace DesktopGridfinity.Interop;

/// <summary>
/// Keeps pinned panels visible when Show Desktop (Win+D) raises the desktop over every app. Windows does not
/// report Show Desktop as such, and the signals it does send (active window changed, windows minimized) can arrive
/// before Explorer has finished raising the desktop. So the watcher:
/// <list type="bullet">
/// <item>re-places every panel on those events, then checks again 150 ms, 500 ms and 1.2 s later;</item>
/// <item>checks once a second whether any panel has ended up behind the desktop, and only then moves it.</item>
/// </list>
/// A check only ever moves a panel that is already behind the desktop, so it can't put one in front of an app.
/// Everything runs on the UI thread that registered the windows.
/// </summary>
internal static class ShowDesktopWatcher
{
    private static readonly TimeSpan[] FollowUps =
    [
        TimeSpan.FromMilliseconds(150),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromMilliseconds(1200)
    ];

    private static readonly TimeSpan GuardInterval = TimeSpan.FromSeconds(1);

    private static readonly Dictionary<IntPtr, Func<bool>> Pinned = new();
    private static NativeMethods.WinEventDelegate? _callback; // kept alive while the hooks exist
    private static IntPtr _foregroundHook;
    private static IntPtr _minimizeHook;
    private static DispatcherTimer? _followUp;
    private static int _followUpStage;
    private static DispatcherTimer? _guard;

    public static void Register(IntPtr hwnd, Func<bool> shouldPinToBottom)
    {
        Pinned[hwnd] = shouldPinToBottom;
        if (_callback is not null)
            return;

        _callback = OnShellEvent;
        _foregroundHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _callback, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
        _minimizeHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_MINIMIZESTART, NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
            IntPtr.Zero, _callback, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);

        _guard = new DispatcherTimer(DispatcherPriority.Background) { Interval = GuardInterval };
        _guard.Tick += (_, _) => RepinPanelsBehindDesktop();
        _guard.Start();
    }

    public static void Unregister(IntPtr hwnd)
    {
        Pinned.Remove(hwnd);
        if (Pinned.Count > 0 || _callback is null)
            return;

        if (_foregroundHook != IntPtr.Zero) NativeMethods.UnhookWinEvent(_foregroundHook);
        if (_minimizeHook != IntPtr.Zero) NativeMethods.UnhookWinEvent(_minimizeHook);
        _foregroundHook = _minimizeHook = IntPtr.Zero;
        _callback = null;
        _followUp?.Stop();
        _guard?.Stop();
        _guard = null;
    }

    private static void OnShellEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint thread, uint time)
    {
        RepinAll();
        StartFollowUps();
    }

    private static void StartFollowUps()
    {
        if (_followUp is null)
        {
            _followUp = new DispatcherTimer(DispatcherPriority.Background);
            _followUp.Tick += (_, _) =>
            {
                _followUp.Stop();
                RepinPanelsBehindDesktop();
                if (++_followUpStage < FollowUps.Length)
                {
                    _followUp.Interval = FollowUps[_followUpStage] - FollowUps[_followUpStage - 1];
                    _followUp.Start();
                }
            };
        }

        _followUp.Stop();
        _followUpStage = 0;
        _followUp.Interval = FollowUps[0];
        _followUp.Start();
    }

    /// <summary>Places every pinned panel directly above the desktop (on shell events).</summary>
    private static void RepinAll()
    {
        foreach (var hwnd in LivePinnedPanels())
            DesktopWindowPinningService.SendToBottom(hwnd);
    }

    /// <summary>Moves only the panels that have ended up behind the desktop.</summary>
    private static void RepinPanelsBehindDesktop()
    {
        foreach (var hwnd in LivePinnedPanels())
        {
            if (DesktopWindowPinningService.IsBehindDesktop(hwnd))
                DesktopWindowPinningService.SendToBottom(hwnd);
        }
    }

    private static List<IntPtr> LivePinnedPanels()
    {
        var result = new List<IntPtr>();
        foreach (var (hwnd, shouldPinToBottom) in Pinned.ToArray())
        {
            if (!NativeMethods.IsWindow(hwnd))
            {
                Pinned.Remove(hwnd);
                continue;
            }
            if (NativeMethods.IsWindowVisible(hwnd) && shouldPinToBottom())
                result.Add(hwnd);
        }
        return result;
    }
}
