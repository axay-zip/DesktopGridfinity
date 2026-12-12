using Avalonia;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.Tests.Services;

public sealed class MonitorMapperTests
{
    private static ScreenInfo Screen(string? name, int w = 2560, int h = 1440, bool primary = true) =>
        new(name, new PixelRect(0, 0, w, h), new PixelRect(0, 25, w, h - 25), 2.0, primary);

    [Fact]
    public void ToDescriptors_FallsBackToIndexName()
    {
        var d = MonitorMapper.ToDescriptors([Screen("Built-in Retina"), Screen(null, primary: false)]);
        Assert.Equal("Built-in Retina", d[0].DeviceName);
        Assert.Equal("screen1", d[1].DeviceName);
    }

    [Fact]
    public void ToDescriptors_MapsWorkingAreaScaleAndPrimary()
    {
        var d = Assert.Single(MonitorMapper.ToDescriptors([Screen("A")]));
        Assert.Equal(new DesktopGridfinity.Core.Models.ScreenRect(0, 25, 2560, 1415), d.WorkingArea);
        Assert.Equal(2.0, d.DpiScale);
        Assert.True(d.IsPrimary);
    }

    [Fact]
    public void ToDescriptors_HashIsStableForSameScreen()
    {
        var a = MonitorMapper.ToDescriptors([Screen("DP-1")])[0].EdidHash;
        var b = MonitorMapper.ToDescriptors([Screen("DP-1")])[0].EdidHash;
        var other = MonitorMapper.ToDescriptors([Screen("DP-1", 1920, 1080)])[0].EdidHash;

        Assert.Equal(a, b);
        Assert.NotEqual(a, other);
        Assert.Equal(16, a.Length);
        Assert.Matches("^[0-9a-f]{16}$", a);
    }
}
