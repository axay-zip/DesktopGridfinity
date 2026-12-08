using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DesktopGridfinity.Interop;

/// <summary>
/// Invokes the native Windows Explorer right-click menu with IContextMenu2/3 message forwarding
/// so dynamic submenus (Open with, Send to) render properly.
/// </summary>
public static class ShellContextMenuService
{
    private const uint CMF_NORMAL = 0x00000000;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const int CmdIdOffset = 1;

    public static bool ShowExplorerContextMenu(Window ownerWindow, string path, System.Windows.Point screenPointDip)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var resolved = ShellIconService.ResolveTargetPath(path);
        var hwnd = new WindowInteropHelper(ownerWindow).Handle;
        if (hwnd == IntPtr.Zero)
            return false;

        var pidl = IntPtr.Zero;
        object? parentFolderObj = null;
        object? contextMenuObj = null;
        var hMenu = IntPtr.Zero;
        HwndSource? hwndSource = null;
        HwndSourceHook? menuHook = null;

        try
        {
            if (SHParseDisplayName(resolved, IntPtr.Zero, out pidl, 0, out _) != 0 || pidl == IntPtr.Zero)
                return false;

            var iidShellFolder = new Guid("000214E6-0000-0000-C000-000000000046");
            if (SHBindToParent(pidl, ref iidShellFolder, out parentFolderObj, out var childPidl) != 0 || parentFolderObj is not IShellFolder folder)
                return false;

            var iidContextMenu = new Guid("000214E4-0000-0000-C000-000000000046");
            IntPtr[] pidls = [childPidl];
            if (folder.GetUIObjectOf(hwnd, 1, pidls, ref iidContextMenu, IntPtr.Zero, out contextMenuObj) != 0 || contextMenuObj is not IContextMenu menu)
                return false;

            var menu2 = contextMenuObj as IContextMenu2;
            var menu3 = contextMenuObj as IContextMenu3;

            hMenu = CreatePopupMenu();
            if (hMenu == IntPtr.Zero)
                return false;

            if (menu.QueryContextMenu(hMenu, 0, CmdIdOffset, 0x7FFF, CMF_NORMAL) < 0)
                return false;

            hwndSource = HwndSource.FromHwnd(hwnd);
            if (hwndSource is not null && (menu3 is not null || menu2 is not null))
            {
                menuHook = (IntPtr _, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (msg is NativeMethods.WM_INITMENUPOPUP or NativeMethods.WM_DRAWITEM or NativeMethods.WM_MEASUREITEM or NativeMethods.WM_MENUCHAR)
                    {
                        if (menu3 is not null)
                        {
                            if (menu3.HandleMenuMsg2((uint)msg, wParam, lParam, out var lResult) == 0)
                            {
                                handled = true;
                                return lResult;
                            }
                        }
                        else if (menu2 is not null && msg != NativeMethods.WM_MENUCHAR)
                        {
                            if (menu2.HandleMenuMsg((uint)msg, wParam, lParam) == 0)
                            {
                                handled = true;
                                return IntPtr.Zero;
                            }
                        }
                    }
                    return IntPtr.Zero;
                };
                hwndSource.AddHook(menuHook);
            }

            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(ownerWindow);
            var px = (int)Math.Round(screenPointDip.X * dpi.DpiScaleX);
            var py = (int)Math.Round(screenPointDip.Y * dpi.DpiScaleY);

            var selected = TrackPopupMenuEx(hMenu, TPM_RETURNCMD | TPM_RIGHTBUTTON, px, py, hwnd, IntPtr.Zero);
            if (selected >= CmdIdOffset)
            {
                var info = new CMINVOKECOMMANDINFOEX
                {
                    cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(),
                    hwnd = hwnd,
                    lpVerb = new IntPtr(selected - CmdIdOffset),
                    nShow = 1
                };
                menu.InvokeCommand(ref info);
            }

            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (hwndSource is not null && menuHook is not null)
                hwndSource.RemoveHook(menuHook);
            if (hMenu != IntPtr.Zero) DestroyMenu(hMenu);
            if (contextMenuObj is not null) Marshal.ReleaseComObject(contextMenuObj);
            if (parentFolderObj is not null) Marshal.ReleaseComObject(parentFolderObj);
            if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string pszName, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHBindToParent(IntPtr pidl, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv, out IntPtr ppidlLast);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hmenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CMINVOKECOMMANDINFOEX
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public IntPtr lpParametersW;
        public IntPtr lpDirectoryW;
        public IntPtr lpTitleW;
        public NativeMethods.POINT ptInvoke;
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214E6-0000-0000-C000-000000000046")]
    private interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, out uint pchEaten, out IntPtr ppidl, ref uint pdwAttributes);
        [PreserveSig] int EnumObjects(IntPtr hwnd, uint grfFlags, out IntPtr ppenumIDList);
        [PreserveSig] int BindToObject(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        [PreserveSig] int CreateViewObject(IntPtr hwndOwner, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int GetAttributesOf(uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref uint rgfInOut);
        [PreserveSig] int GetUIObjectOf(IntPtr hwndOwner, uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref Guid riid, IntPtr rgfReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        [PreserveSig] int GetDisplayNameOf(IntPtr pidl, uint uFlags, out IntPtr pName);
        [PreserveSig] int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName, uint uFlags, out IntPtr ppidlOut);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214E4-0000-0000-C000-000000000046")]
    private interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F4-0000-0000-C000-000000000046")]
    private interface IContextMenu2
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719")]
    private interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
        [PreserveSig] int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr plResult);
    }
}
