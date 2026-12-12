using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Platform;

/// <summary>Everything OS-specific the app needs. One implementation per OS, chosen at start-up.</summary>
public interface IPlatformServices
{
    PlatformCapabilities Capabilities { get; }

    /// <summary>Pins the window to the desktop layer and hides it from the taskbar/Dock/app switcher.</summary>
    void ConfigureDesktopWindow(Window window);

    /// <summary>The item's icon (honouring CustomIconPath), or null to show the fallback glyph.</summary>
    Task<Bitmap?> GetIconAsync(GridfinityItem item, int sizePx, CancellationToken cancellationToken = default);

    bool Launch(GridfinityItem item);

    void Reveal(string path);

    IAutostart Autostart { get; }

    /// <summary>Null when <see cref="PlatformCapabilities.GlobalHotkey"/> is false.</summary>
    IGlobalHotkey? Hotkey { get; }

    /// <summary>Directories whose direct children count as "on the Desktop".</summary>
    IReadOnlyList<string> DesktopDirectories { get; }
}

public interface IAutostart
{
    bool IsEnabled();
    void SetEnabled(bool enabled);
}

public interface IGlobalHotkey : IDisposable
{
    event EventHandler? Pressed;
    bool Register(GlobalHotkeyConfig cfg);
    void Unregister();
}
