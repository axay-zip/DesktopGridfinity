using System.Windows.Interop;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Interop;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0xDF01;
    private readonly HwndSource _source;
    private bool _registered;

    public event EventHandler? HotkeyPressed;

    public GlobalHotkeyService()
    {
        var parameters = new HwndSourceParameters("DesktopGridfinityHotkeyHost")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = 0
        };

        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public bool UpdateHotkey(GlobalHotkeyConfig config)
    {
        Unregister();

        if (!config.Enabled || config.VirtualKey <= 0)
            return true;

        var mods = (uint)config.Modifiers | 0x4000;
        _registered = NativeMethods.RegisterHotKey(_source.Handle, HotkeyId, mods, (uint)config.VirtualKey);
        return _registered;
    }

    public void Unregister()
    {
        if (_registered)
        {
            NativeMethods.UnregisterHotKey(_source.Handle, HotkeyId);
            _registered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
