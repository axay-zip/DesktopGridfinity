using Avalonia.Controls;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.Platform;

public static class BackdropMapper
{
    private static readonly WindowTransparencyLevel[] Blurred =
        [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent];

    private static readonly WindowTransparencyLevel[] TransparentOnly = [WindowTransparencyLevel.Transparent];

    /// <summary>Window transparency hints, best first, for a backdrop material on this platform.</summary>
    public static IReadOnlyList<WindowTransparencyLevel> ToHints(BackdropMaterial material, PlatformCapabilities caps)
    {
        ArgumentNullException.ThrowIfNull(caps);
        if (!caps.Blur || material == BackdropMaterial.ClearGlass)
            return TransparentOnly;
        return Blurred;
    }
}
