using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class RgbaTests
{
    [Fact]
    public void ContrastRatio_BlackOnWhite_Is21()
    {
        Assert.Equal(21.0, Rgba.ContrastRatio(new Rgba(0, 0, 0), new Rgba(255, 255, 255)), 2);
    }

    [Fact]
    public void ContrastRatio_IsSymmetric()
    {
        var a = new Rgba(10, 120, 200);
        var b = new Rgba(240, 240, 240);
        Assert.Equal(Rgba.ContrastRatio(a, b), Rgba.ContrastRatio(b, a), 6);
    }

    [Fact]
    public void CompositeOver_HalfAlphaBlackOverWhite_IsMidGrey()
    {
        var c = new Rgba(0, 0, 0, 128).CompositeOver(new Rgba(255, 255, 255));
        Assert.Equal(new Rgba(127, 127, 127, 255), c);
    }

    [Fact]
    public void Mix_RoundsPerChannelAndKeepsAlphaOfFirst()
    {
        var m = Rgba.Mix(new Rgba(64, 128, 192, 200), new Rgba(0, 0, 0), 0.88);
        Assert.Equal(new Rgba(8, 15, 23, 200), m);
    }

    [Fact]
    public void WithAlpha_ReplacesAlphaOnly()
    {
        Assert.Equal(new Rgba(1, 2, 3, 9), new Rgba(1, 2, 3).WithAlpha(9));
    }

    [Fact]
    public void EnsureContrast_ReturnsColourUnchangedWhenAlreadyEnough()
    {
        var c = new Rgba(20, 30, 40);
        Assert.Equal(c, Rgba.EnsureContrast(c, new Rgba(255, 255, 255), 4.5, new Rgba(0, 0, 0)));
    }

    [Fact]
    public void EnsureContrast_MixesTowardTargetJustEnough()
    {
        var white = new Rgba(255, 255, 255);
        var result = Rgba.EnsureContrast(new Rgba(0x40, 0x80, 0xC0), white, 7.0, new Rgba(0, 0, 0));

        Assert.True(Rgba.ContrastRatio(result, white) >= 7.0);
        // One step less mixing would not have been enough: it is the lightest readable shade.
        var lighter = new Rgba((byte)Math.Min(255, result.R + 6), (byte)Math.Min(255, result.G + 6), (byte)Math.Min(255, result.B + 6));
        Assert.True(Rgba.ContrastRatio(lighter, white) < 7.0);
    }
}
