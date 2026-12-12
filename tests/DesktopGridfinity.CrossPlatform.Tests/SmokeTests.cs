using DesktopGridfinity.CrossPlatform.Platform;
using Avalonia;
using Avalonia.Headless.XUnit;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.Tests;

public sealed class SmokeTests
{
    [AvaloniaFact]
    public void App_StartsHeadless_AndLoadsConfigFromTempDir()
    {
        Assert.IsType<App>(Application.Current);

        using var dir = new TempDir();
        var coordinator = new AppCoordinator(new ConfigManager(dir.Path), new NullPlatformServices(), () => []);

        Assert.Equal(2, coordinator.Config.Gridfinities.Count);
        Assert.True(File.Exists(dir.Combine("config.json")));
    }
}
