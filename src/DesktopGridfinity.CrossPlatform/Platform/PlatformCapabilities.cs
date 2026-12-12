using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform;

public enum SupportLevel
{
    Supported,
    BestEffort,
    Unsupported
}

/// <summary>What this OS/session can do. Settings and menus hide anything that is false or Unsupported.</summary>
public sealed record PlatformCapabilities(
    SupportLevel PinToDesktop,
    bool GlobalHotkey,
    bool Tray,
    bool Blur,
    bool DesktopDoubleClick,
    bool ShellContextMenu)
{
    /// <summary>Everything off: used by headless tests and as a fallback.</summary>
    public static PlatformCapabilities None { get; } = new(SupportLevel.Unsupported, false, false, false, false, false);

    public static PlatformCapabilities For(HostOs os, LinuxSession? session)
    {
        switch (os)
        {
            case HostOs.MacOS:
                return new PlatformCapabilities(SupportLevel.Supported, GlobalHotkey: true, Tray: true, Blur: true,
                    DesktopDoubleClick: false, ShellContextMenu: false);

            case HostOs.Linux:
                var s = session ?? new LinuxSession(false, "Other");
                // GNOME has no tray without the AppIndicator extension, so the quick-hide pill stands in for it.
                var tray = s.Desktop != "GNOME";
                return s.IsWayland
                    ? new PlatformCapabilities(SupportLevel.BestEffort, GlobalHotkey: false, tray, Blur: false, false, false)
                    : new PlatformCapabilities(SupportLevel.Supported, GlobalHotkey: true, tray, Blur: s.Desktop == "KDE", false, false);

            default:
                // The Windows build is the WPF app; this app on Windows is unsupported but should still run.
                return new PlatformCapabilities(SupportLevel.Unsupported, false, Tray: true, Blur: true, false, false);
        }
    }
}
