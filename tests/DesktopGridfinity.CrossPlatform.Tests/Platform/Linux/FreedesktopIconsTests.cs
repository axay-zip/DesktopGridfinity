using DesktopGridfinity.CrossPlatform.Platform.Linux;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform.Linux;

public sealed class FreedesktopIconsTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly string _icons;

    public FreedesktopIconsTests()
    {
        _icons = _dir.Combine("icons");
        Touch("Yaru/48x48/places/folder.png");
        Touch("hicolor/48x48/places/folder.png");
        Touch("hicolor/16x16/mimetypes/image-png.png");
        Touch("hicolor/32x32/mimetypes/image-png.png");
        Touch("hicolor/128x128/mimetypes/image-png.png");
        Touch("hicolor/64x64/mimetypes/image-x-generic.png");
        Touch("hicolor/48x48/mimetypes/text-x-generic.png");
        Touch("hicolor/scalable/apps/org.gnome.TextEditor.svg");
        Touch("hicolor/48x48/apps/org.gnome.TextEditor.png");
    }

    public void Dispose() => _dir.Dispose();

    private void Touch(string relative)
    {
        var path = Path.Combine(_icons, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    private FreedesktopIcons Icons(Func<string, string?>? mime = null) =>
        new([_icons], "Yaru", mime ?? (_ => null));

    [Fact]
    public void ResolveIconFile_PrefersThemeOverHicolor() =>
        Assert.Equal(Path.Combine(_icons, "Yaru/48x48/places/folder.png"), Icons().ResolveIconFile("folder", 48));

    [Fact]
    public void ResolveIconFile_PicksNearestLargerSize() =>
        Assert.Equal(Path.Combine(_icons, "hicolor/32x32/mimetypes/image-png.png"), Icons().ResolveIconFile("image-png", 24));

    [Fact]
    public void ResolveIconFile_FallsBackToLargestWhenNoneIsBigEnough() =>
        Assert.Equal(Path.Combine(_icons, "hicolor/128x128/mimetypes/image-png.png"), Icons().ResolveIconFile("image-png", 256));

    [Fact]
    public void ResolveIconFile_PrefersPngAtSameFit_ElseScalableSvg()
    {
        Assert.Equal(Path.Combine(_icons, "hicolor/48x48/apps/org.gnome.TextEditor.png"), Icons().ResolveIconFile("org.gnome.TextEditor", 48));
        Assert.Equal(Path.Combine(_icons, "hicolor/scalable/apps/org.gnome.TextEditor.svg"), Icons().ResolveIconFile("org.gnome.TextEditor", 96));
    }

    [Fact]
    public void ResolveIconFile_AbsolutePathIsReturnedAsIs()
    {
        var file = _dir.Combine("custom.png");
        File.WriteAllText(file, "x");
        Assert.Equal(file, Icons().ResolveIconFile(file, 48));
    }

    [Fact]
    public void IconNameForPath_Folder() => Assert.Equal("folder", Icons().IconNameForPath("/home/u/Music", isFolder: true));

    [Fact]
    public void IconNameForPath_UsesDesktopEntryIcon()
    {
        var launcher = _dir.Combine("editor.desktop");
        File.WriteAllText(launcher, "[Desktop Entry]\nName=Editor\nIcon=org.gnome.TextEditor\nExec=gnome-text-editor\n");
        Assert.Equal("org.gnome.TextEditor", Icons().IconNameForPath(launcher, isFolder: false));
    }

    [Fact]
    public void IconNameForPath_MapsMimeToIconName() =>
        Assert.Equal("image-png", Icons(_ => "image/png").IconNameForPath("/x/a.png", isFolder: false));

    [Fact]
    public void IconNameForPath_FallsBackToGenericForMajorType() =>
        Assert.Equal("image-x-generic", Icons(_ => "image/webp").IconNameForPath("/x/a.webp", isFolder: false));

    [Fact]
    public void IconNameForPath_FinalFallbackIsTextGeneric() =>
        Assert.Equal("text-x-generic", Icons(_ => "application/x-unknown").IconNameForPath("/x/a.bin", isFolder: false));
}

public sealed class IconThemeNameTests
{
    [Fact]
    public void DetectedThemeWins() =>
        Assert.Equal("Yaru", LinuxIcons.ChooseTheme("Yaru", _ => true));

    [Fact]
    public void NoDetectedTheme_UsesAdwaitaWhenInstalled() =>
        Assert.Equal("Adwaita", LinuxIcons.ChooseTheme(null, t => t == "Adwaita"));

    [Fact]
    public void NoDetectedTheme_AndNoAdwaita_UsesHicolor() =>
        Assert.Equal("hicolor", LinuxIcons.ChooseTheme("", _ => false));
}
