using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class DominantColorTests
{
    private static byte[] Image(int width, int height, Func<int, (byte R, byte G, byte B)> pixelAt)
    {
        var bytes = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            var (r, g, b) = pixelAt(i);
            bytes[i * 4] = b;
            bytes[i * 4 + 1] = g;
            bytes[i * 4 + 2] = r;
            bytes[i * 4 + 3] = 255;
        }
        return bytes;
    }

    private static void AssertNear(Rgba expected, Rgba actual, int tolerance = 8)
    {
        Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
        Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
        Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
        Assert.Equal(255, actual.A);
    }

    [Fact]
    public void FromBgra32_SolidImage_ReturnsThatColour()
    {
        var px = Image(64, 32, _ => (40, 90, 200));
        AssertNear(new Rgba(40, 90, 200), DominantColor.FromBgra32(px, 64, 32));
    }

    [Fact]
    public void FromBgra32_IgnoresNearWhiteMajority()
    {
        // 70 % white, 30 % green.
        var px = Image(100, 10, i => i % 10 < 7 ? ((byte)255, (byte)255, (byte)255) : ((byte)30, (byte)120, (byte)60));
        AssertNear(new Rgba(30, 120, 60), DominantColor.FromBgra32(px, 100, 10));
    }

    [Fact]
    public void FromBgra32_AllBlack_ReturnsBlack()
    {
        var px = Image(16, 16, _ => (0, 0, 0));
        AssertNear(new Rgba(0, 0, 0), DominantColor.FromBgra32(px, 16, 16), tolerance: 0);
    }

    [Fact]
    public void FromBgra32_LargeImage_IsSampledAndStillCorrect()
    {
        // 1000 x 500 = 500 000 px: exercises the stride path.
        var px = Image(1000, 500, _ => (200, 60, 30));
        AssertNear(new Rgba(200, 60, 30), DominantColor.FromBgra32(px, 1000, 500));
    }
}
