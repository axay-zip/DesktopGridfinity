using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests;

public sealed class LayoutEngineTests
{
    private static readonly MonitorDescriptor Left = new("DISPLAY1", "HASH_A", new ScreenRect(0, 0, 1920, 1040), 1.5, true);
    private static readonly MonitorDescriptor Right = new("DISPLAY2", "HASH_B", new ScreenRect(1920, 0, 2560, 1400), 1.0, false);

    private static (AppConfig Config, GridfinityConfig Gridfinity) Setup(bool rolledUp = false)
    {
        var g = new GridfinityConfig { MonitorDeviceName = "DISPLAY1", MonitorEdidHash = "HASH_A", IsRolledUp = rolledUp };
        return (new AppConfig { Gridfinities = [g] }, g);
    }

    [Fact]
    public void SnapAndCommit_PicksMonitorContainingCentre()
    {
        var (cfg, g) = Setup();

        var placement = LayoutEngine.SnapAndCommit(cfg, g, new ScreenRect(2400, 300, 400, 300), [], [Left, Right]);

        Assert.NotNull(placement);
        Assert.Equal("DISPLAY2", placement.Monitor.DeviceName);
        Assert.Equal("DISPLAY2", g.MonitorDeviceName);
        Assert.Equal("HASH_B", g.MonitorEdidHash);
        Assert.Equal((2400 - 1920) / 2560.0, g.NormalizedBounds.X, 6);
    }

    [Fact]
    public void SnapAndCommit_CentreOffEveryMonitor_FallsBackToStoredMonitor()
    {
        var (cfg, g) = Setup();

        var placement = LayoutEngine.SnapAndCommit(cfg, g, new ScreenRect(-5000, -5000, 400, 300), [], [Left, Right]);

        Assert.Equal("DISPLAY1", placement!.Monitor.DeviceName);
    }

    [Theory]
    [InlineData(17, true)]   // threshold = 12 DIP × 1.5 = 18 px
    [InlineData(19, false)]
    public void SnapAndCommit_SnapsToEdgeWithinThreshold(double distance, bool snaps)
    {
        var (cfg, g) = Setup();
        cfg.SnapDistanceDip = 12;

        var placement = LayoutEngine.SnapAndCommit(cfg, g, new ScreenRect(distance, 400, 400, 300), [], [Left]);

        Assert.Equal(snaps ? 0 : distance, placement!.PhysicalRect.Left);
    }

    [Fact]
    public void SnapAndCommit_ClampsToMinimumSize()
    {
        var (cfg, g) = Setup();

        var placement = LayoutEngine.SnapAndCommit(cfg, g, new ScreenRect(500, 400, 50, 40), [], [Left]);

        Assert.Equal(ScreenCoordinateService.DefaultMinGridfinityWidth * 1.5, placement!.PhysicalRect.Width);
        Assert.Equal(ScreenCoordinateService.DefaultMinGridfinityHeight * 1.5, placement.PhysicalRect.Height);
    }

    [Fact]
    public void SnapAndCommit_RolledUp_PreservesNormalisedHeight()
    {
        var (cfg, g) = Setup(rolledUp: true);
        g.NormalizedBounds = new NormalizedRect(0.1, 0.1, 0.25, 0.5);

        var placement = LayoutEngine.SnapAndCommit(cfg, g, new ScreenRect(600, 300, 480, 40), [], [Left]);

        Assert.Equal(40, placement!.PhysicalRect.Height); // header-only height is not clamped up
        Assert.Equal(0.5, g.NormalizedBounds.Height, 6);
    }

    [Fact]
    public void SnapAndCommit_NoMonitors_ReturnsNullAndLeavesConfig()
    {
        var (cfg, g) = Setup();
        var before = g.NormalizedBounds;

        Assert.Null(LayoutEngine.SnapAndCommit(cfg, g, new ScreenRect(10, 10, 400, 300), [], []));
        Assert.Same(before, g.NormalizedBounds);
        Assert.Equal("DISPLAY1", g.MonitorDeviceName);
    }

    [Fact]
    public void CreateNewGridfinity_CascadesAndWrapsAfterSix()
    {
        var cfg = new AppConfig { Gridfinities = [] };

        var created = Enumerable.Range(0, 7).Select(_ => LayoutEngine.CreateNewGridfinity(cfg, [Right, Left])).ToList();

        Assert.Equal(7, cfg.Gridfinities.Count);
        Assert.Equal("Gridfinity 1", created[0].Title);
        Assert.Equal("Gridfinity 7", created[6].Title);
        Assert.Equal(new NormalizedRect(0.28, 0.08, 0.24, 0.38), created[0].NormalizedBounds);
        Assert.Equal(0.28 + 5 * 0.035, created[5].NormalizedBounds.X, 9);
        Assert.Equal(0.28, created[6].NormalizedBounds.X, 9); // wraps after six
        Assert.All(created, g => Assert.Equal("DISPLAY1", g.MonitorDeviceName)); // primary monitor
        Assert.All(created, g => Assert.Equal(ResizeEdge.Right, g.ActiveResizeEdge));
    }

    [Fact]
    public void CreateNewGridfinity_NoMonitors_LeavesMonitorEmpty()
    {
        var cfg = new AppConfig { Gridfinities = [] };
        var g = LayoutEngine.CreateNewGridfinity(cfg, []);
        Assert.Equal(string.Empty, g.MonitorDeviceName);
        Assert.Equal(string.Empty, g.MonitorEdidHash);
    }

    [Fact]
    public void ComputeInitialPlacement_UsesStoredMonitorAndNormalisedBounds()
    {
        var (_, g) = Setup();
        g.MonitorDeviceName = "DISPLAY2";
        g.MonitorEdidHash = "HASH_B";
        g.NormalizedBounds = new NormalizedRect(0.5, 0.5, 0.25, 0.25);

        var placement = LayoutEngine.ComputeInitialPlacement(g, [Left, Right]);

        Assert.Equal("DISPLAY2", placement!.Monitor.DeviceName);
        Assert.Equal(new ScreenRect(1920 + 1280, 700, 640, 350), placement.PhysicalRect);
        Assert.Null(LayoutEngine.ComputeInitialPlacement(g, []));
    }

    [Fact]
    public void TopologyProfile_CaptureThenApply_RestoresBounds()
    {
        var (cfg, g) = Setup();
        g.NormalizedBounds = new NormalizedRect(0.1, 0.2, 0.3, 0.4);
        LayoutEngine.CaptureTopologyProfile(cfg, [Left, Right]);

        g.NormalizedBounds = new NormalizedRect(0.9, 0.9, 0.1, 0.1);
        g.MonitorDeviceName = "elsewhere";

        Assert.True(LayoutEngine.ApplyTopologyProfile(cfg, [Right, Left]));
        Assert.Equal(new NormalizedRect(0.1, 0.2, 0.3, 0.4), g.NormalizedBounds);
        Assert.Equal("DISPLAY1", g.MonitorDeviceName);
    }

    [Fact]
    public void ApplyTopologyProfile_UnknownTopology_ReturnsFalse()
    {
        var (cfg, g) = Setup();
        LayoutEngine.CaptureTopologyProfile(cfg, [Left, Right]);
        var before = g.NormalizedBounds;

        Assert.False(LayoutEngine.ApplyTopologyProfile(cfg, [Left]));
        Assert.Same(before, g.NormalizedBounds);
    }
}
