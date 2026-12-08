using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace DesktopGridfinity.Interop;

/// <summary>
/// Detects double-clicks strictly on empty Windows desktop space (ignoring desktop icons).
/// </summary>
public sealed class DesktopDoubleClickService : IDisposable
{
    private readonly NativeMethods.LowLevelMouseProc _proc;
    private IntPtr _hookHandle;
    private long _lastClickTicks;
    private NativeMethods.POINT _lastClickPoint;

    public bool Enabled { get; set; } = true;
    public event EventHandler? DesktopDoubleClicked;

    public DesktopDoubleClickService()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookHandle != IntPtr.Zero)
            return;

        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        var moduleHandle = NativeMethods.GetModuleHandle(curModule?.ModuleName);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _proc, moduleHandle, 0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (Enabled && nCode >= 0 && wParam.ToInt32() == NativeMethods.WM_LBUTTONUP)
        {
            var hookStruct = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
            if (IsEmptyDesktopUnderCursor(hookStruct.pt))
            {
                var now = Environment.TickCount64;
                var dblTime = NativeMethods.GetDoubleClickTime();
                var dx = Math.Abs(hookStruct.pt.X - _lastClickPoint.X);
                var dy = Math.Abs(hookStruct.pt.Y - _lastClickPoint.Y);

                if (now - _lastClickTicks <= dblTime && dx <= 6 && dy <= 6)
                {
                    _lastClickTicks = 0;
                    var pt = hookStruct.pt;
                    // Verify via UI Automation off the hook critical path before toggling
                    Task.Run(() =>
                    {
                        if (!IsDesktopIconAtPoint(pt))
                            DesktopDoubleClicked?.Invoke(this, EventArgs.Empty);
                    });
                }
                else
                {
                    _lastClickTicks = now;
                    _lastClickPoint = hookStruct.pt;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static bool IsEmptyDesktopUnderCursor(NativeMethods.POINT pt)
    {
        var hwnd = NativeMethods.WindowFromPoint(pt);
        if (hwnd == IntPtr.Zero)
            return false;

        var cls = GetWindowClass(hwnd);
        if (cls is not "SysListView32" and not "SHELLDLL_DefView" and not "WorkerW" and not "Progman")
            return false;

        if (cls == "SysListView32")
        {
            var parent = NativeMethods.GetParent(hwnd);
            return GetWindowClass(parent) == "SHELLDLL_DefView";
        }

        return true;
    }

    private static bool IsDesktopIconAtPoint(NativeMethods.POINT pt)
    {
        try
        {
            var el = AutomationElement.FromPoint(new System.Windows.Point(pt.X, pt.Y));
            if (el is null)
                return false;

            var ctrlType = el.Current.ControlType;
            return ctrlType == ControlType.ListItem ||
                   ctrlType == ControlType.DataItem ||
                   ctrlType == ControlType.Edit;
        }
        catch
        {
            return false;
        }
    }

    private static string GetWindowClass(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;
        var sb = new StringBuilder(128);
        _ = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public void Dispose()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }
}
