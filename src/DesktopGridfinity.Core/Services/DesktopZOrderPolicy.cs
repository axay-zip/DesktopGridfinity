namespace DesktopGridfinity.Core.Services;

/// <summary>A top-level window as the Windows pinning code sees it.</summary>
/// <param name="HasShellView">Hosts SHELLDLL_DefView, the desktop icon view.</param>
public readonly record struct ZOrderWindow(nint Handle, string ClassName, bool HasShellView, bool IsTopmost);

/// <summary>
/// Where a pinned panel goes in the Windows z-order: directly above the desktop, below every app window.
/// "The desktop" is the highest window that hosts the desktop icons. Normally that is Progman at the bottom, but
/// Show Desktop (Win+D) moves the icon view into a WorkerW and raises it over the apps; the panels must follow
/// it there or they end up hidden behind it.
/// </summary>
public static class DesktopZOrderPolicy
{
    /// <summary>HWND_TOP: the top of the non-topmost windows.</summary>
    public static readonly nint InsertAtTop = 0;

    /// <summary>HWND_BOTTOM: used only when no desktop window can be found.</summary>
    public static readonly nint InsertAtBottom = 1;

    public static bool IsDesktopShell(ZOrderWindow w) =>
        w.HasShellView && w.ClassName is "Progman" or "WorkerW";

    /// <summary>The hwndInsertAfter for SetWindowPos.</summary>
    /// <param name="windowsTopToBottom">Top-level windows in z-order, as EnumWindows lists them.</param>
    /// <param name="self">The panel being placed; skipped.</param>
    public static nint InsertAfterFor(IReadOnlyList<ZOrderWindow> windowsTopToBottom, nint self)
    {
        var desktop = IndexOf(windowsTopToBottom, IsDesktopShell);
        if (desktop < 0)
            desktop = IndexOf(windowsTopToBottom, w => w.ClassName == "Progman");
        if (desktop < 0)
            return InsertAtBottom;

        // The window just above the desktop, ignoring ourselves. A topmost window is never used: putting a normal
        // window after a topmost one can make it topmost too.
        for (var i = desktop - 1; i >= 0; i--)
        {
            var w = windowsTopToBottom[i];
            if (w.Handle == self) continue;
            return w.IsTopmost ? InsertAtTop : w.Handle;
        }
        return InsertAtTop;
    }

    private static int IndexOf(IReadOnlyList<ZOrderWindow> windows, Func<ZOrderWindow, bool> match)
    {
        for (var i = 0; i < windows.Count; i++)
            if (match(windows[i])) return i;
        return -1;
    }
}
