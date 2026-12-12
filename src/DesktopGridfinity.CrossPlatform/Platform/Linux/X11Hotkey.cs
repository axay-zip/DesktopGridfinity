using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>
/// A global shortcut on X11 through XGrabKey on the root window. It uses its own Display connection on a
/// background thread, and grabs the combination with every Caps Lock / Num Lock state so those locks don't break it.
/// </summary>
internal sealed unsafe class X11Hotkey : IGlobalHotkey
{
    private static readonly uint[] LockVariants = [0, X11.LockMask, X11.Mod2Mask, X11.LockMask | X11.Mod2Mask];
    private static int s_grabFailed;

    private readonly object _gate = new();
    private Thread? _thread;
    private volatile bool _stop;
    private IntPtr _display;
    private IntPtr _root;
    private int _keycode;
    private uint _modifiers;

    public event EventHandler? Pressed;

    public bool Register(GlobalHotkeyConfig cfg)
    {
        ArgumentNullException.ThrowIfNull(cfg);
        Unregister();
        if (!cfg.Enabled || HotkeyKeyMap.ToX11Keysym(cfg.VirtualKey) is not { } keysym)
            return false;

        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _stop = false;
        _thread = new Thread(() => Run((IntPtr)(long)keysym, HotkeyKeyMap.ToX11Modifiers(cfg.Modifiers), ready))
        {
            IsBackground = true,
            Name = "X11 hotkey"
        };
        _thread.Start();
        return ready.Task.Wait(TimeSpan.FromSeconds(3)) && ready.Task.Result;
    }

    private void Run(IntPtr keysym, uint modifiers, TaskCompletionSource<bool> ready)
    {
        try
        {
            _display = X11.XOpenDisplay(IntPtr.Zero);
            if (_display == IntPtr.Zero) { ready.TrySetResult(false); return; }
            _root = X11.XDefaultRootWindow(_display);
            _keycode = X11.XKeysymToKeycode(_display, keysym);
            _modifiers = modifiers;
            if (_keycode == 0) { ready.TrySetResult(false); Close(); return; }

            // Another client already holding the combination answers BadAccess, and Xlib's default handler would
            // end the process. Swap in a recording handler just around the grab, then put the previous one back.
            Interlocked.Exchange(ref s_grabFailed, 0);
            var previous = X11.XSetErrorHandler((IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int>)&OnXError);
            foreach (var variant in LockVariants)
                X11.XGrabKey(_display, _keycode, modifiers | variant, _root, true, X11.GrabModeAsync, X11.GrabModeAsync);
            X11.XSync(_display, false);
            X11.XSetErrorHandler(previous);

            if (Volatile.Read(ref s_grabFailed) != 0)
            {
                ready.TrySetResult(false);
                Close();
                return;
            }

            ready.TrySetResult(true);
            while (!_stop)
            {
                while (X11.XPending(_display) > 0)
                {
                    X11.XNextEvent(_display, out var ev);
                    if (ev.Type == X11.KeyPress && ev.KeyCode == (uint)_keycode)
                        ThreadPool.QueueUserWorkItem(_ => Pressed?.Invoke(this, EventArgs.Empty));
                }

                Thread.Sleep(30);
            }

            foreach (var variant in LockVariants)
                X11.XUngrabKey(_display, _keycode, _modifiers | variant, _root);
            X11.XSync(_display, false);
            Close();
        }
        catch (Exception ex)
        {
            CrashLog.Write("X11Hotkey", ex);
            ready.TrySetResult(false);
        }
    }

    private void Close()
    {
        lock (_gate)
        {
            if (_display == IntPtr.Zero) return;
            X11.XCloseDisplay(_display);
            _display = IntPtr.Zero;
        }
    }

    public void Unregister()
    {
        var thread = _thread;
        if (thread is null) return;
        _stop = true;
        thread.Join(TimeSpan.FromSeconds(2));
        _thread = null;
    }

    public void Dispose() => Unregister();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnXError(IntPtr display, IntPtr errorEvent)
    {
        Interlocked.Exchange(ref s_grabFailed, 1);
        return 0;
    }
}
