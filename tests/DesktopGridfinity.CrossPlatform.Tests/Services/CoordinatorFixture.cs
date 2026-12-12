using Avalonia;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.Tests.Services;

/// <summary>A coordinator over a temp data root, a fake Desktop folder and one 1920×1080 screen.</summary>
public sealed class CoordinatorFixture : IDisposable
{
    public TempDir Dir { get; } = new();
    public string Desktop { get; }
    public NullPlatformServices Platform { get; }
    public AppCoordinator Coordinator { get; }

    public CoordinatorFixture(PlatformCapabilities? caps = null, IGlobalHotkey? hotkey = null)
    {
        Desktop = Dir.Combine("Desktop");
        Directory.CreateDirectory(Desktop);
        Platform = new NullPlatformServices(caps ?? PlatformCapabilities.None, [Desktop], hotkey);
        Coordinator = new AppCoordinator(new ConfigManager(Dir.Combine("data")), Platform,
            () => [new ScreenInfo("Screen", new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 0, 1920, 1040), 1.0, true)]);
    }

    public string DataRoot => Dir.Combine("data");

    /// <summary>Reloads config.json from disk, to check what was saved.</summary>
    public Core.Models.AppConfig Saved() => new ConfigManager(DataRoot).Load();

    public void Dispose() => Dir.Dispose();
}
