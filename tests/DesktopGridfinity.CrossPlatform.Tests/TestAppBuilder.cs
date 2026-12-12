using Avalonia;
using Avalonia.Headless;
using DesktopGridfinity.CrossPlatform;
using DesktopGridfinity.CrossPlatform.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace DesktopGridfinity.CrossPlatform.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
