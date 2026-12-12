using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform;

public partial class App : Application
{
    /// <summary>The running coordinator; null in headless tests, which have no desktop lifetime.</summary>
    public AppCoordinator? Coordinator { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Coordinator = new AppCoordinator(new ConfigManager(), PlatformServicesFactory.Create(),
                () => CurrentScreens(desktop));
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Avalonia reports screens per window; any open window sees the same set.</summary>
    private static IReadOnlyList<ScreenInfo> CurrentScreens(IClassicDesktopStyleApplicationLifetime desktop) =>
        desktop.Windows.FirstOrDefault()?.Screens.All.Select(ScreenInfo.From).ToList() ?? [];

    private void OnTrayClicked(object? sender, EventArgs e) { }

    private void OnToggleQuickHide(object? sender, EventArgs e) { }

    private void OnNewGridfinity(object? sender, EventArgs e) { }

    private void OnSettings(object? sender, EventArgs e) { }

    private void OnQuit(object? sender, EventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }
}
