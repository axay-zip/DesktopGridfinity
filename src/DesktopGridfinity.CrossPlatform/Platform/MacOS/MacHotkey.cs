using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Platform.MacOS;

/// <summary>
/// A system-wide shortcut through Carbon's RegisterEventHotKey. It works while other apps have focus and, unlike an
/// event tap, needs no Accessibility permission.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe class MacHotkey : IGlobalHotkey
{
    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";
    private const uint KeyboardEventClass = 0x6B657962; // 'keyb'
    private const uint HotKeyPressedKind = 5;            // kEventHotKeyPressed
    private const uint Signature = 0x44474644;           // 'DGFD'

    [StructLayout(LayoutKind.Sequential)]
    private struct EventTypeSpec { public uint EventClass; public uint EventKind; }

    [StructLayout(LayoutKind.Sequential)]
    private struct EventHotKeyID { public uint Signature; public uint Id; }

    [DllImport(Carbon)] private static extern IntPtr GetApplicationEventTarget();
    [DllImport(Carbon)] private static extern int InstallEventHandler(IntPtr target, IntPtr handler, uint numTypes, EventTypeSpec* list, IntPtr userData, out IntPtr handlerRef);
    [DllImport(Carbon)] private static extern int RemoveEventHandler(IntPtr handlerRef);
    [DllImport(Carbon)] private static extern int RegisterEventHotKey(uint keyCode, uint modifiers, EventHotKeyID id, IntPtr target, uint options, out IntPtr hotKeyRef);
    [DllImport(Carbon)] private static extern int UnregisterEventHotKey(IntPtr hotKeyRef);

    private GCHandle _self;
    private IntPtr _handlerRef;
    private IntPtr _hotKeyRef;

    public event EventHandler? Pressed;

    public bool Register(GlobalHotkeyConfig cfg)
    {
        ArgumentNullException.ThrowIfNull(cfg);
        Unregister();
        if (!cfg.Enabled || HotkeyKeyMap.ToMacKeyCode(cfg.VirtualKey) is not { } keyCode)
            return false;

        try
        {
            if (_handlerRef == IntPtr.Zero)
            {
                _self = GCHandle.Alloc(this);
                var spec = new EventTypeSpec { EventClass = KeyboardEventClass, EventKind = HotKeyPressedKind };
                var handler = (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int>)&OnHotKey;
                if (InstallEventHandler(GetApplicationEventTarget(), handler, 1, &spec, GCHandle.ToIntPtr(_self), out _handlerRef) != 0)
                    return false;
            }

            var id = new EventHotKeyID { Signature = Signature, Id = 1 };
            return RegisterEventHotKey(keyCode, HotkeyKeyMap.ToMacModifiers(cfg.Modifiers), id, GetApplicationEventTarget(), 0, out _hotKeyRef) == 0;
        }
        catch (Exception ex)
        {
            CrashLog.Write("MacHotkey.Register", ex);
            return false;
        }
    }

    public void Unregister()
    {
        if (_hotKeyRef != IntPtr.Zero)
        {
            UnregisterEventHotKey(_hotKeyRef);
            _hotKeyRef = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        Unregister();
        if (_handlerRef != IntPtr.Zero)
        {
            RemoveEventHandler(_handlerRef);
            _handlerRef = IntPtr.Zero;
        }

        if (_self.IsAllocated) _self.Free();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static int OnHotKey(IntPtr nextHandler, IntPtr theEvent, IntPtr userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is MacHotkey self)
                self.Pressed?.Invoke(self, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            CrashLog.Write("MacHotkey.Pressed", ex);
        }

        return 0; // noErr
    }
}
