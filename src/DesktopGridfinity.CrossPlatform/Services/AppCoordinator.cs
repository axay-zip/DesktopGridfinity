using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.CrossPlatform.Services;

/// <summary>Owns the loaded configuration and every Gridfinity window's state.</summary>
public sealed class AppCoordinator
{
    private readonly ConfigManager _configManager;

    public AppCoordinator(ConfigManager configManager)
    {
        _configManager = configManager ?? throw new ArgumentNullException(nameof(configManager));
        Config = _configManager.Load();
    }

    public AppConfig Config { get; }
}
