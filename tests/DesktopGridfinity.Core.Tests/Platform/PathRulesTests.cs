using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests.Platform;

public sealed class PathRulesTests
{
    [Theory]
    [InlineData(HostOs.Linux, StringComparison.Ordinal)]
    [InlineData(HostOs.Windows, StringComparison.OrdinalIgnoreCase)]
    [InlineData(HostOs.MacOS, StringComparison.OrdinalIgnoreCase)]
    public void Comparison_PerOs(HostOs os, StringComparison expected) => Assert.Equal(expected, PathRules.Comparison(os));

    [Fact]
    public void ShortcutExtensions_Windows_AreLnkAndUrlOnly() =>
        Assert.Equal(new[] { ".lnk", ".url" }, PathRules.ShortcutExtensions(HostOs.Windows));

    [Fact]
    public void FormatDisplayName_Linux_StripsDesktopExtension() =>
        Assert.Equal("firefox", DesktopItemTransferService.FormatDisplayName("/home/u/Desktop/firefox.desktop", HostOs.Linux));

    [Fact]
    public void FormatDisplayName_Windows_KeepsAppExtension() =>
        Assert.Equal("Tool.app", DesktopItemTransferService.FormatDisplayName(@"C:\x\Tool.app", HostOs.Windows));

    [Fact]
    public void FormatDisplayName_Windows_StripsLnk() =>
        Assert.Equal("Tool", DesktopItemTransferService.FormatDisplayName(@"C:\x\Tool.lnk", HostOs.Windows));

    [Fact]
    public void FormatDisplayName_MacOS_StripsAppAndWebloc()
    {
        Assert.Equal("Safari", DesktopItemTransferService.FormatDisplayName("/Applications/Safari.app/", HostOs.MacOS));
        Assert.Equal("Docs", DesktopItemTransferService.FormatDisplayName("/Users/u/Desktop/Docs.webloc", HostOs.MacOS));
    }

    [Fact]
    public void FormatDisplayName_Linux_KeepsLnkCaseSensitivelyUnrelatedNames() =>
        Assert.Equal("notes.txt", DesktopItemTransferService.FormatDisplayName("/home/u/notes.txt", HostOs.Linux));
}
