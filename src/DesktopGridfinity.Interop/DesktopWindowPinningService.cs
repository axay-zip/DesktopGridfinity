using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Interop;

/// <summary>
/// Pins Gridfinity windows cleanly above the Windows Desktop (Progman/WorkerW)
/// and below regular application windows, with live pin/topmost switching and physical-pixel placement.
/// </summary>
public static class DesktopWindowPinningService
{
    public static void ConfigureDesktopWindow(
        Window window,
        Func<ResizeEdge?> getAllowedResizeEdge,
        Func<bool> shouldPinToBottom,
        int resizeGripPixels = 7)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

        if (shouldPinToBottom())
            SendToBottom(hwnd);

        // Show Desktop (Win+D) raises the desktop over every app; re-place the panels whenever the active window
        // changes so they follow it up, and drop back down when an app comes forward again.
        ShowDesktopWatcher.Register(hwnd, shouldPinToBottom);

        var source = HwndSource.FromHwnd(hwnd);
        source?.AddHook((IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
        {
            switch (msg)
            {
                case NativeMethods.WM_DESTROY:
                    ShowDesktopWatcher.Unregister(h);
                    break;

                case NativeMethods.WM_MOUSEACTIVATE when shouldPinToBottom():
                    handled = true;
                    return new IntPtr(NativeMethods.MA_NOACTIVATE);

                case NativeMethods.WM_WINDOWPOSCHANGING when shouldPinToBottom():
                {
                    var pos = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
                    if ((pos.flags & NativeMethods.SWP_NOZORDER) == 0)
                    {
                        // IntPtr.Zero is HWND_TOP, a valid answer while Show Desktop has raised the desktop.
                        var insertAfter = GetInsertAfterAboveDesktop(h);
                        if (insertAfter != h)
                        {
                            pos.hwndInsertAfter = insertAfter;
                            Marshal.StructureToPtr(pos, lParam, false);
                        }
                    }
                    break;
                }

                case NativeMethods.WM_NCHITTEST:
                {
                    var allowed = getAllowedResizeEdge();
                    if (allowed is not null)
                    {
                        var hit = HitTestResizeBorder(h, lParam, resizeGripPixels, allowed.Value);
                        if (hit != NativeMethods.HTCLIENT)
                        {
                            handled = true;
                            return new IntPtr(hit);
                        }
                    }
                    break;
                }
            }

            return IntPtr.Zero;
        });
    }

    public static void ApplyTopmostState(Window window, bool stayOnTop)
    {
        window.Topmost = stayOnTop;
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        if (stayOnTop)
        {
            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_TOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }
        else
        {
            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_NOTOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            SendToBottom(hwnd);
        }
    }

    public static ScreenRect GetWindowBoundsPhysical(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(hwnd, out var rc))
            return new ScreenRect(rc.Left, rc.Top, rc.Right - rc.Left, rc.Bottom - rc.Top);

        return new ScreenRect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
    }

    public static void SetWindowPositionPhysical(Window window, double left, double top)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            window.Left = left;
            window.Top = top;
            return;
        }

        NativeMethods.SetWindowPos(
            hwnd,
            IntPtr.Zero,
            (int)Math.Round(left),
            (int)Math.Round(top),
            0,
            0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    public static void SetWindowBoundsPhysical(Window window, ScreenRect physicalRect, bool includeHeight = true)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            window.Left = physicalRect.Left;
            window.Top = physicalRect.Top;
            window.Width = physicalRect.Width;
            if (includeHeight) window.Height = physicalRect.Height;
            return;
        }

        if (includeHeight)
        {
            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                (int)Math.Round(physicalRect.Left),
                (int)Math.Round(physicalRect.Top),
                (int)Math.Round(physicalRect.Width),
                (int)Math.Round(physicalRect.Height),
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        }
        else
        {
            NativeMethods.GetWindowRect(hwnd, out var current);
            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                (int)Math.Round(physicalRect.Left),
                (int)Math.Round(physicalRect.Top),
                (int)Math.Round(physicalRect.Width),
                current.Bottom - current.Top,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        }
    }

    public static void SendToBottom(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd != IntPtr.Zero)
            SendToBottom(hwnd);
    }

    public static void SendToBottom(IntPtr hwnd)
    {
        var insertAfter = GetInsertAfterAboveDesktop(hwnd);
        if (insertAfter == hwnd)
            return;

        NativeMethods.SetWindowPos(
            hwnd,
            insertAfter,
            0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>The window to place a panel after so it sits directly above the desktop (see <see cref="DesktopZOrderPolicy"/>).</summary>
    private static IntPtr GetInsertAfterAboveDesktop(IntPtr selfHwnd) =>
        DesktopZOrderPolicy.InsertAfterFor(WindowsDownToDesktop(), selfHwnd);

    /// <summary>True when the panel is below the desktop, for example after Show Desktop raised it.</summary>
    internal static bool IsBehindDesktop(IntPtr hwnd) =>
        DesktopZOrderPolicy.IsBehindDesktop(WindowsDownToDesktop(), hwnd);

    /// <summary>
    /// Top-level windows from the top of the z-order down to the first window hosting the desktop icons; only
    /// those matter, so listing stops there.
    /// </summary>
    private static List<ZOrderWindow> WindowsDownToDesktop()
    {
        var windows = new List<ZOrderWindow>();
        var className = new StringBuilder(64);
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            className.Clear();
            NativeMethods.GetClassName(hwnd, className, className.Capacity);
            var cls = className.ToString();
            var hasShellView = cls is "Progman" or "WorkerW"
                && NativeMethods.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero;
            var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            var w = new ZOrderWindow(hwnd, cls, hasShellView, (exStyle & NativeMethods.WS_EX_TOPMOST) != 0);
            windows.Add(w);
            return !DesktopZOrderPolicy.IsDesktopShell(w);
        }, IntPtr.Zero);
        return windows;
    }

    private static int HitTestResizeBorder(IntPtr hwnd, IntPtr lParam, int grip, ResizeEdge allowed)
    {
        var screenX = (short)(lParam.ToInt64() & 0xFFFF);
        var screenY = (short)((lParam.ToInt64() >> 16) & 0xFFFF);

        if (HwndSource.FromHwnd(hwnd)?.RootVisual is not Window window)
            return NativeMethods.HTCLIENT;

        var pt = window.PointFromScreen(new System.Windows.Point(screenX, screenY));
        var w = window.ActualWidth;
        var h = window.ActualHeight;

        var left = pt.X <= grip;
        var right = pt.X >= w - grip;
        var top = pt.Y <= grip;
        var bottom = pt.Y >= h - grip;

        return allowed switch
        {
            ResizeEdge.Left => left ? NativeMethods.HTLEFT : NativeMethods.HTCLIENT,
            ResizeEdge.Right => right ? NativeMethods.HTRIGHT : NativeMethods.HTCLIENT,
            ResizeEdge.Top => top ? NativeMethods.HTTOP : NativeMethods.HTCLIENT,
            ResizeEdge.Bottom => bottom ? NativeMethods.HTBOTTOM : NativeMethods.HTCLIENT,
            ResizeEdge.All => (top && left) ? NativeMethods.HTTOPLEFT
                            : (top && right) ? NativeMethods.HTTOPRIGHT
                            : (bottom && left) ? NativeMethods.HTBOTTOMLEFT
                            : (bottom && right) ? NativeMethods.HTBOTTOMRIGHT
                            : left ? NativeMethods.HTLEFT
                            : right ? NativeMethods.HTRIGHT
                            : top ? NativeMethods.HTTOP
                            : bottom ? NativeMethods.HTBOTTOM
                            : NativeMethods.HTCLIENT,
            _ => NativeMethods.HTCLIENT
        };
    }
}
