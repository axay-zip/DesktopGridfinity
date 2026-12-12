using System.Security.Cryptography;
using System.Text;
using Avalonia;
using Avalonia.Platform;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Services;

/// <summary>A screen as Avalonia reports it (all rectangles in physical pixels).</summary>
public sealed record ScreenInfo(string? DisplayName, PixelRect Bounds, PixelRect WorkingArea, double Scaling, bool IsPrimary)
{
    public static ScreenInfo From(Screen screen) =>
        new(screen.DisplayName, screen.Bounds, screen.WorkingArea, screen.Scaling, screen.IsPrimary);
}

public static class MonitorMapper
{
    /// <summary>
    /// Converts screens into Core monitor descriptors. macOS and Linux expose no EDID, so the "hash" is derived from
    /// the screen name and resolution: stable across restarts, different when the panel or its mode changes.
    /// </summary>
    public static IReadOnlyList<MonitorDescriptor> ToDescriptors(IReadOnlyList<ScreenInfo> screens)
    {
        ArgumentNullException.ThrowIfNull(screens);
        var result = new List<MonitorDescriptor>(screens.Count);
        for (var i = 0; i < screens.Count; i++)
        {
            var s = screens[i];
            var name = string.IsNullOrWhiteSpace(s.DisplayName) ? $"screen{i}" : s.DisplayName;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{name}|{s.Bounds.Width}x{s.Bounds.Height}")))
                [..16].ToLowerInvariant();
            var wa = s.WorkingArea;
            result.Add(new MonitorDescriptor(name, hash, new ScreenRect(wa.X, wa.Y, wa.Width, wa.Height), s.Scaling, s.IsPrimary));
        }
        return result;
    }
}
