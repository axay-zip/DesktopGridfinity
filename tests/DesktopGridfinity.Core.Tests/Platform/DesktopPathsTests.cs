using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests.Platform;

public sealed class DesktopPathsTests
{
    [Fact]
    public void IsOnDesktop_Linux_IsCaseSensitive()
    {
        string[] dirs = ["/home/u/Desktop"];
        Assert.False(DesktopPaths.IsOnDesktop("/home/u/desktop/a.txt", dirs, HostOs.Linux));
        Assert.True(DesktopPaths.IsOnDesktop("/home/u/Desktop/a.txt", dirs, HostOs.Linux));
    }

    [Fact]
    public void IsOnDesktop_Windows_IsCaseInsensitive()
    {
        string[] dirs = [@"C:\Users\u\Desktop", @"C:\Users\Public\Desktop"];
        Assert.True(DesktopPaths.IsOnDesktop(@"c:\users\U\desktop\a.txt", dirs, HostOs.Windows));
        Assert.True(DesktopPaths.IsOnDesktop(@"C:\Users\Public\Desktop\Shared.lnk", dirs, HostOs.Windows));
        Assert.False(DesktopPaths.IsOnDesktop(@"C:\Users\u\Desktop\Sub\a.txt", dirs, HostOs.Windows));
    }

    [Fact]
    public void IsOnDesktop_FolderWithTrailingSeparator_UsesItsParent()
    {
        string[] dirs = ["/home/u/Desktop"];
        Assert.True(DesktopPaths.IsOnDesktop("/home/u/Desktop/Projects/", dirs, HostOs.Linux));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("a.txt")]
    public void IsOnDesktop_NoParent_IsFalse(string path) =>
        Assert.False(DesktopPaths.IsOnDesktop(path, ["/home/u/Desktop"], HostOs.Linux));
}
