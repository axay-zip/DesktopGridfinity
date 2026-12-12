using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using DesktopGridfinity.Core.Models;
using Microsoft.Win32;
using MediaColor = System.Windows.Media.Color;

namespace DesktopGridfinity.Interop;

public static class DwmBackdropService
{
    /// <summary>
    /// True when DWM can render Mica/Acrylic/Tabbed system backdrops (Windows 11 22H2, build 22621, or newer).
    /// </summary>
    public static bool SupportsSystemBackdrop { get; } = Environment.OSVersion.Version.Build >= 22621;

    public static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
                return value == 1;
        }
        catch
        {
        }
        return false;
    }

    public static MediaColor GetWindowsAccentColor()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int abgr)
            {
                var bytes = BitConverter.GetBytes(abgr);
                return MediaColor.FromRgb(bytes[0], bytes[1], bytes[2]);
            }

            if (NativeMethods.DwmGetColorizationColor(out var colorization, out _) == 0)
            {
                return MediaColor.FromRgb(
                    (byte)((colorization >> 16) & 0xFF),
                    (byte)((colorization >> 8) & 0xFF),
                    (byte)(colorization & 0xFF));
            }
        }
        catch
        {
        }

        return MediaColor.FromRgb(0x00, 0x78, 0xD4);
    }

    public static void ApplyBackdrop(Window window, BackdropMaterial material, bool isDarkTheme, bool metroSmallCorners = true)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        var margins = new NativeMethods.MARGINS
        {
            cxLeftWidth = -1,
            cxRightWidth = -1,
            cyTopHeight = -1,
            cyBottomHeight = -1
        };
        NativeMethods.DwmExtendFrameIntoClientArea(hwnd, ref margins);

        var darkFlag = isDarkTheme ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(
            hwnd,
            NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE,
            ref darkFlag,
            Marshal.SizeOf<int>());

        var cornerPref = metroSmallCorners ? NativeMethods.DWMWCP_ROUNDSMALL : NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(
            hwnd,
            NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref cornerPref,
            Marshal.SizeOf<int>());

        var backdropType = material switch
        {
            BackdropMaterial.Mica => NativeMethods.DWMSBT_MAINWINDOW,
            BackdropMaterial.Acrylic => NativeMethods.DWMSBT_TRANSIENTWINDOW,
            BackdropMaterial.Tabbed => NativeMethods.DWMSBT_TABBEDWINDOW,
            BackdropMaterial.ClearGlass => NativeMethods.DWMSBT_NONE,
            _ => NativeMethods.DWMSBT_TRANSIENTWINDOW
        };

        NativeMethods.DwmSetWindowAttribute(
            hwnd,
            NativeMethods.DWMWA_SYSTEMBACKDROP_TYPE,
            ref backdropType,
            Marshal.SizeOf<int>());
    }
}
