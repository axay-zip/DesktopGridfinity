using DesktopGridfinity.CrossPlatform.Platform.Linux;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform.Linux;

public sealed class MimeGlobsTests
{
    private static MimeGlobs Globs() => MimeGlobs.Parse("""
        # comment
        50:application/pdf:*.pdf
        50:image/png:*.png
        10:text/plain:*.txt
        60:text/x-makefile:makefile
        50:text/x-c++src:*.C:cs
        """);

    [Fact]
    public void MimeFor_MatchesExtensionCaseInsensitively()
    {
        Assert.Equal("application/pdf", Globs().MimeFor("/d/Report.PDF"));
        Assert.Equal("image/png", Globs().MimeFor("/d/a.png"));
    }

    [Fact]
    public void MimeFor_MatchesWholeFileName() => Assert.Equal("text/x-makefile", Globs().MimeFor("/src/makefile"));

    [Fact]
    public void MimeFor_UnknownIsNull() => Assert.Null(Globs().MimeFor("/d/a.zzz"));
}
