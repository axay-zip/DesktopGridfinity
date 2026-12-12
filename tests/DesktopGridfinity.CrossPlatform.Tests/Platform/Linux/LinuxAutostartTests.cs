using DesktopGridfinity.CrossPlatform.Platform.Linux;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform.Linux;

public sealed class LinuxAutostartTests
{
    private static string Read(TempDir dir) => File.ReadAllText(dir.Combine("desktopgridfinity.desktop"));

    [Fact]
    public void LinuxAutostart_WritesDesktopFileWithMinimized()
    {
        using var dir = new TempDir();
        var autostart = new LinuxAutostart(dir.Path, "/opt/desktopgridfinity/DesktopGridfinity");

        autostart.SetEnabled(true);

        var text = Read(dir);
        Assert.Contains("[Desktop Entry]", text);
        Assert.Contains("Type=Application", text);
        Assert.Contains("Exec=\"/opt/desktopgridfinity/DesktopGridfinity\" --minimized", text);
        Assert.True(autostart.IsEnabled());
    }

    [Fact]
    public void LinuxAutostart_QuotesExecPathWithSpaces()
    {
        using var dir = new TempDir();
        new LinuxAutostart(dir.Path, "/home/me/My Apps/Desktop$Grid\"finity").SetEnabled(true);

        // Desktop Entry spec: inside quotes, " $ ` \ are backslash-escaped, and the backslash is escaped again as a string value.
        Assert.Contains("Exec=\"/home/me/My Apps/Desktop\\\\$Grid\\\\\"finity\" --minimized", Read(dir));
    }

    [Fact]
    public void LinuxAutostart_DoublesPercentSigns()
    {
        using var dir = new TempDir();
        new LinuxAutostart(dir.Path, "/opt/100%/DesktopGridfinity").SetEnabled(true);
        Assert.Contains("Exec=\"/opt/100%%/DesktopGridfinity\" --minimized", Read(dir));
    }

    [Fact]
    public void LinuxAutostart_Disable_RemovesFile()
    {
        using var dir = new TempDir();
        var autostart = new LinuxAutostart(dir.Path, "/opt/x");
        autostart.SetEnabled(true);

        autostart.SetEnabled(false);

        Assert.False(autostart.IsEnabled());
        Assert.False(File.Exists(dir.Combine("desktopgridfinity.desktop")));
    }
}
