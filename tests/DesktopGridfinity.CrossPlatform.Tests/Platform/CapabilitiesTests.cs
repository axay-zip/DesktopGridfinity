using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform;

public sealed class CapabilitiesTests
{
    [Fact]
    public void For_MacOS_SupportsPinHotkeyTrayBlur()
    {
        var c = PlatformCapabilities.For(HostOs.MacOS, null);
        Assert.Equal(SupportLevel.Supported, c.PinToDesktop);
        Assert.True(c.GlobalHotkey);
        Assert.True(c.Tray);
        Assert.True(c.Blur);
        Assert.False(c.DesktopDoubleClick);
        Assert.False(c.ShellContextMenu);
    }

    [Fact]
    public void For_LinuxX11Kde_HasHotkeyTrayAndBlur()
    {
        var c = PlatformCapabilities.For(HostOs.Linux, new LinuxSession(false, "KDE"));
        Assert.Equal(SupportLevel.Supported, c.PinToDesktop);
        Assert.True(c.GlobalHotkey);
        Assert.True(c.Tray);
        Assert.True(c.Blur);
        Assert.False(c.DesktopDoubleClick);
    }

    [Fact]
    public void For_LinuxX11Gnome_HasHotkeyButNoTrayOrBlur()
    {
        var c = PlatformCapabilities.For(HostOs.Linux, new LinuxSession(false, "GNOME"));
        Assert.True(c.GlobalHotkey);
        Assert.False(c.Tray);
        Assert.False(c.Blur);
    }

    [Fact]
    public void For_LinuxWaylandGnome_HidesHotkeyAndTray()
    {
        var c = PlatformCapabilities.For(HostOs.Linux, new LinuxSession(true, "GNOME"));
        Assert.Equal(SupportLevel.BestEffort, c.PinToDesktop);
        Assert.False(c.GlobalHotkey);
        Assert.False(c.Tray);
        Assert.False(c.Blur);
        Assert.False(c.DesktopDoubleClick);
    }

    [Fact]
    public void For_LinuxWaylandKde_HasTrayButNoHotkeyOrBlur()
    {
        var c = PlatformCapabilities.For(HostOs.Linux, new LinuxSession(true, "KDE"));
        Assert.False(c.GlobalHotkey);
        Assert.True(c.Tray);
        Assert.False(c.Blur);
    }

    [Theory]
    [InlineData("ubuntu:GNOME", "GNOME")]
    [InlineData("KDE", "KDE")]
    [InlineData("xfce", "XFCE")]
    [InlineData("X-Cinnamon", "Other")]
    [InlineData(null, "Other")]
    public void Detect_ParsesColonSeparatedDesktop(string? xdgCurrentDesktop, string expected)
    {
        var s = LinuxSession.Detect(k => k == "XDG_CURRENT_DESKTOP" ? xdgCurrentDesktop : null);
        Assert.Equal(expected, s.Desktop);
        Assert.False(s.IsWayland);
    }

    [Fact]
    public void Detect_WaylandFromWaylandDisplay() =>
        Assert.True(LinuxSession.Detect(k => k == "WAYLAND_DISPLAY" ? "wayland-0" : null).IsWayland);

    [Fact]
    public void Detect_WaylandFromSessionType() =>
        Assert.True(LinuxSession.Detect(k => k == "XDG_SESSION_TYPE" ? "Wayland" : null).IsWayland);
}
