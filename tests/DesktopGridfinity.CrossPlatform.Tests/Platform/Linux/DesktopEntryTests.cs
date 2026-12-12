using DesktopGridfinity.CrossPlatform.Platform.Linux;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform.Linux;

public sealed class DesktopEntryTests
{
    [Fact]
    public void DesktopEntry_Parse_ReadsNameIconExec()
    {
        var entry = DesktopEntry.Parse("""
            # a comment
            [Desktop Entry]
            Type=Application
            Name=Text Editor
            Name[de]=Texteditor
            Icon=org.gnome.TextEditor
            Exec=gnome-text-editor %U
            NoDisplay=true
            """);

        Assert.NotNull(entry);
        Assert.Equal("Text Editor", entry.Name);
        Assert.Equal("org.gnome.TextEditor", entry.Icon);
        Assert.Equal("gnome-text-editor %U", entry.Exec);
        Assert.True(entry.NoDisplay);
    }

    [Fact]
    public void DesktopEntry_Parse_IgnoresOtherGroups()
    {
        var entry = DesktopEntry.Parse("""
            [Desktop Action new-window]
            Name=New Window
            Icon=wrong
            [Desktop Entry]
            Name=Files
            [Another Group]
            Icon=also-wrong
            """);

        Assert.NotNull(entry);
        Assert.Equal("Files", entry.Name);
        Assert.Null(entry.Icon);
        Assert.False(entry.NoDisplay);
    }

    [Fact]
    public void DesktopEntry_Parse_ReturnsNullWithoutMainGroup() =>
        Assert.Null(DesktopEntry.Parse("[Something]\nName=x"));
}
