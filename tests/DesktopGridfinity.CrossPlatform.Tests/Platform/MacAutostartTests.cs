using System.Xml.Linq;
using DesktopGridfinity.CrossPlatform.Platform.MacOS;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform;

public sealed class MacAutostartTests
{
    private const string Exe = "/Applications/DesktopGridfinity.app/Contents/MacOS/DesktopGridfinity";

    [Fact]
    public void SetEnabled_WritesPlistWithMinimizedArg()
    {
        using var dir = new TempDir();
        var agents = dir.Combine("LaunchAgents");
        var autostart = new MacAutostart(agents, Exe);

        autostart.SetEnabled(true);

        var plist = Path.Combine(agents, "io.github.desktopgridfinity.plist");
        Assert.True(File.Exists(plist));
        var dict = XDocument.Load(plist).Root!.Element("dict")!;
        var keys = dict.Elements("key").Select(k => k.Value).ToList();
        Assert.Contains("Label", keys);
        Assert.Contains("RunAtLoad", keys);
        var args = dict.Elements("key").First(k => k.Value == "ProgramArguments")
            .ElementsAfterSelf().First().Elements("string").Select(s => s.Value).ToList();
        Assert.Equal([Exe, "--minimized"], args);
        Assert.Equal("io.github.desktopgridfinity",
            dict.Elements("key").First(k => k.Value == "Label").ElementsAfterSelf().First().Value);
        Assert.Equal("true", dict.Elements("key").First(k => k.Value == "RunAtLoad").ElementsAfterSelf().First().Name.LocalName);
    }

    [Fact]
    public void SetEnabled_EscapesXmlInPath()
    {
        using var dir = new TempDir();
        var autostart = new MacAutostart(dir.Path, "/Users/a&b/<x>/DesktopGridfinity");

        autostart.SetEnabled(true);

        var text = XDocument.Load(Path.Combine(dir.Path, "io.github.desktopgridfinity.plist"))
            .Descendants("string").Select(s => s.Value).ToList();
        Assert.Contains("/Users/a&b/<x>/DesktopGridfinity", text);
    }

    [Fact]
    public void SetEnabled_False_RemovesPlist()
    {
        using var dir = new TempDir();
        var autostart = new MacAutostart(dir.Path, Exe);
        autostart.SetEnabled(true);

        autostart.SetEnabled(false);

        Assert.False(File.Exists(Path.Combine(dir.Path, "io.github.desktopgridfinity.plist")));
    }

    [Fact]
    public void IsEnabled_ReflectsFile()
    {
        using var dir = new TempDir();
        var autostart = new MacAutostart(dir.Path, Exe);
        Assert.False(autostart.IsEnabled());

        File.WriteAllText(Path.Combine(dir.Path, "io.github.desktopgridfinity.plist"), "<plist/>");

        Assert.True(autostart.IsEnabled());
    }
}
