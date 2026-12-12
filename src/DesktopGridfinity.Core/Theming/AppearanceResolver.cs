using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Theming;

/// <summary>
/// The effective appearance of one Gridfinity after applying its per-Gridfinity overrides on top of the global settings.
/// <see cref="AccentHex"/> is null when the system accent colour should be used.
/// </summary>
public sealed record ResolvedAppearance(
    BackdropMaterial Backdrop,
    double Opacity,
    BackgroundStyleMode BackgroundStyle,
    string? PrimaryHex,
    string? SecondaryHex,
    string? AccentHex,
    IconSizeMode IconSize);

public static class AppearanceResolver
{
    public static ResolvedAppearance Resolve(AppConfig global, GridfinityConfig gridfinity)
    {
        ArgumentNullException.ThrowIfNull(global);
        ArgumentNullException.ThrowIfNull(gridfinity);

        var globalAccent = global.SyncWindowsAccent ? null : NullIfBlank(global.CustomAccentHex);
        var ov = gridfinity.Appearance;
        if (ov is null || !ov.OverrideGlobal)
        {
            return new ResolvedAppearance(
                global.GlobalBackdrop,
                global.GlobalOpacity,
                global.GlobalBackgroundStyle,
                NullIfBlank(global.GlobalBackgroundColorHex),
                NullIfBlank(global.GlobalGradientSecondaryHex),
                globalAccent,
                global.GlobalIconSize);
        }

        return new ResolvedAppearance(
            ov.Backdrop ?? global.GlobalBackdrop,
            ov.Opacity ?? global.GlobalOpacity,
            ov.BackgroundStyle ?? global.GlobalBackgroundStyle,
            NullIfBlank(ov.BackgroundColorHex) ?? NullIfBlank(global.GlobalBackgroundColorHex),
            NullIfBlank(ov.GradientSecondaryHex) ?? NullIfBlank(global.GlobalGradientSecondaryHex),
            NullIfBlank(ov.AccentColorHex) ?? globalAccent,
            ov.IconSize ?? global.GlobalIconSize);
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
