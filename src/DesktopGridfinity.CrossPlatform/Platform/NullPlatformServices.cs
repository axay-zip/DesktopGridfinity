using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Platform;

/// <summary>No OS integration: used by headless tests and when no platform implementation applies.</summary>
public sealed class NullPlatformServices : IPlatformServices
{
    public NullPlatformServices(PlatformCapabilities? capabilities = null, IReadOnlyList<string>? desktopDirectories = null,
        IGlobalHotkey? hotkey = null)
    {
        Hotkey = hotkey;
        Capabilities = capabilities ?? PlatformCapabilities.None;
        DesktopDirectories = desktopDirectories ?? [];
    }

    public PlatformCapabilities Capabilities { get; }
    public IReadOnlyList<string> DesktopDirectories { get; }
    public IAutostart Autostart { get; } = new NullAutostart();
    public IGlobalHotkey? Hotkey { get; }

    /// <summary>Items passed to <see cref="Launch"/> and paths passed to <see cref="Reveal"/> (for tests).</summary>
    public List<GridfinityItem> Launched { get; } = [];
    public List<string> Revealed { get; } = [];

    public void ConfigureDesktopWindow(Window window) { }

    public Task<Bitmap?> GetIconAsync(GridfinityItem item, int sizePx, CancellationToken cancellationToken = default) =>
        Task.FromResult<Bitmap?>(null);

    public bool Launch(GridfinityItem item)
    {
        Launched.Add(item);
        return false;
    }

    public void Reveal(string path) => Revealed.Add(path);

    private sealed class NullAutostart : IAutostart
    {
        private bool _enabled;
        public bool IsEnabled() => _enabled;
        public void SetEnabled(bool enabled) => _enabled = enabled;
    }
}
