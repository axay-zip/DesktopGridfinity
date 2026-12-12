using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests;

public sealed class ScreenCoordinateServiceTests
{
    [Fact]
    public void NormalizedRoundTrip_PreservesRelativeGeometryAcrossResolutions()
    {
        var fourK = new ScreenRect(0, 0, 3840, 2100);
        var original = new ScreenRect(384, 210, 960, 840);

        var norm = ScreenCoordinateService.ToNormalized(original, fourK);
        var laptop13 = new ScreenRect(0, 0, 1280, 700);
        var scaled = ScreenCoordinateService.FromNormalized(norm, laptop13);

        Assert.Equal(128, scaled.Left);
        Assert.Equal(70, scaled.Top);
        Assert.Equal(320, scaled.Width);
        Assert.Equal(280, scaled.Height);
    }

    [Fact]
    public void ToNormalized_DoesNotThrowWhenNarrowPanelIsAtRightEdgeOfWideScreen()
    {
        // Regression test for §4.6: 170px panel at right edge of 5120x1440 ultrawide (x > 0.95)
        var ultrawide = new ScreenRect(0, 0, 5120, 1440);
        var narrowRight = new ScreenRect(4950, 1330, 170, 110);

        var norm = ScreenCoordinateService.ToNormalized(narrowRight, ultrawide);

        Assert.InRange(norm.X, 0.0, 0.95);
        Assert.InRange(norm.Y, 0.0, 0.95);
        Assert.InRange(norm.Width, 0.05, 1.0);
        Assert.InRange(norm.Height, 0.05, 1.0);
    }

    [Fact]
    public void FromNormalized_ClampsOutOfBoundsRectInsideWorkingArea()
    {
        var smallScreen = new ScreenRect(100, 50, 1000, 600);
        var offscreenNorm = new NormalizedRect(0.95, 0.92, 0.40, 0.50);

        var clamped = ScreenCoordinateService.FromNormalized(offscreenNorm, smallScreen);

        Assert.True(clamped.Left >= smallScreen.Left);
        Assert.True(clamped.Top >= smallScreen.Top);
        Assert.True(clamped.Right <= smallScreen.Right);
        Assert.True(clamped.Bottom <= smallScreen.Bottom);
    }

    [Fact]
    public void ApplyMagneticSnap_SnapsToWorkingAreaEdgesAndNeighbors()
    {
        var workingArea = new ScreenRect(0, 0, 1920, 1040);
        var neighbor = new ScreenRect(350, 40, 300, 400);
        var candidate = new ScreenRect(8, 45, 280, 300);

        var snapped = ScreenCoordinateService.ApplyMagneticSnap(
            candidate,
            workingArea,
            [neighbor],
            snapToEdges: true,
            snapToNeighbors: true,
            threshold: 12);

        Assert.Equal(0, snapped.Left);
        Assert.Equal(40, snapped.Top);
    }

    [Fact]
    public void ApplyMagneticSnap_SnapsAdjacentToNeighborWithGap()
    {
        var workingArea = new ScreenRect(0, 0, 1920, 1040);
        var neighbor = new ScreenRect(300, 40, 300, 400);
        var candidate = new ScreenRect(614, 44, 280, 300);

        var snapped = ScreenCoordinateService.ApplyMagneticSnap(
            candidate,
            workingArea,
            [neighbor],
            snapToEdges: true,
            snapToNeighbors: true,
            threshold: 12);

        Assert.Equal(608, snapped.Left);
        Assert.Equal(40, snapped.Top);
    }

    [Fact]
    public void ComputeTopologyKey_IsOrderIndependentForSecondaryMonitors()
    {
        var m1 = new MonitorDescriptor(@"\\.\DISPLAY1", "HASH_A", new ScreenRect(0, 0, 2560, 1440), 1.0, true);
        var m2 = new MonitorDescriptor(@"\\.\DISPLAY2", "HASH_B", new ScreenRect(2560, 0, 1920, 1080), 1.25, false);
        var m3 = new MonitorDescriptor(@"\\.\DISPLAY3", "HASH_C", new ScreenRect(-1920, 0, 1920, 1080), 1.0, false);

        var keyA = ScreenCoordinateService.ComputeTopologyKey([m1, m2, m3]);
        var keyB = ScreenCoordinateService.ComputeTopologyKey([m3, m1, m2]);

        Assert.Equal(keyA, keyB);
    }

    [Theory]
    [InlineData(280, IconSizeMode.Small, 3)]
    [InlineData(280, IconSizeMode.Medium, 3)]
    [InlineData(280, IconSizeMode.Large, 2)]
    [InlineData(500, IconSizeMode.CompactList, 1)]
    public void CalculateGridColumns_AdaptsToWidthAndIconSize(double width, IconSizeMode mode, int expected)
    {
        Assert.Equal(expected, ScreenCoordinateService.CalculateGridColumns(width, mode));
    }

    [Theory]
    [InlineData(300, IconSizeMode.Medium, 95)]
    [InlineData(150, IconSizeMode.Large, 144)]
    [InlineData(400, IconSizeMode.CompactList, 396)]
    [InlineData(60, IconSizeMode.Small, 68)]
    public void CalculateTileWidth_MatchesLegacyFormula(double viewportWidth, IconSizeMode mode, double expected)
    {
        Assert.Equal(expected, ScreenCoordinateService.CalculateTileWidth(viewportWidth, mode));
    }
}
