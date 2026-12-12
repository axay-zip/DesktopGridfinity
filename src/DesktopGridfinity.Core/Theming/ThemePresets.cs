using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Theming;

/// <summary>
/// A named global appearance. Presets never change the theme mode: each has a surface for the dark theme
/// and one for the light theme, and <see cref="ThemePresets.ApplyTo"/> picks the one for the theme in effect.
/// </summary>
public sealed record ThemePreset(
    string Id,
    string DisplayName,
    BackdropMaterial Backdrop,
    double Opacity,
    BackgroundStyleMode BackgroundStyle,
    string DarkPrimaryHex,
    string DarkSecondaryHex,
    string LightPrimaryHex,
    string LightSecondaryHex);

public static class ThemePresets
{
    public static IReadOnlyList<ThemePreset> All { get; } =
    [
        new("frosted", "Frosted", BackdropMaterial.Acrylic, 0.70, BackgroundStyleMode.TintedGlass, "#1C212B", "#11161F", "#F3F5F8", "#E6EAF0"),
        new("midnight", "Midnight", BackdropMaterial.Mica, 0.92, BackgroundStyleMode.SubtleGradient, "#0B1020", "#1A1F3A", "#E6E9F5", "#D5DAEE"),
        new("paper", "Paper", BackdropMaterial.Mica, 0.95, BackgroundStyleMode.Solid, "#2B2824", "#201E1B", "#F7F5F0", "#ECE8DF"),
        new("clear", "Clear Glass", BackdropMaterial.ClearGlass, 0.25, BackgroundStyleMode.TintedGlass, "#10141C", "#10141C", "#F5F7FA", "#F5F7FA")
    ];

    /// <summary>Contrast the wallpaper tint keeps with the text; above 4.5 because the surface is translucent.</summary>
    private const double WallpaperContrast = 7.0;

    /// <summary>
    /// A preset tinted from the wallpaper's dominant colour. Each variant keeps as much of the colour as it can
    /// while staying readable: it is darkened (dark theme) or lightened (light theme) only as far as needed.
    /// </summary>
    public static ThemePreset FromWallpaper(Rgba dominant)
    {
        var black = new Rgba(0, 0, 0);
        var white = new Rgba(255, 255, 255);
        dominant = dominant.WithAlpha(255);

        var dark = Rgba.EnsureContrast(dominant, PaletteBuilder.ForegroundFor(isDark: true), WallpaperContrast, black);
        var light = Rgba.EnsureContrast(dominant, PaletteBuilder.ForegroundFor(isDark: false), WallpaperContrast, white);

        return new ThemePreset(
            "wallpaper",
            "Match Wallpaper",
            BackdropMaterial.Acrylic,
            0.78,
            BackgroundStyleMode.SubtleGradient,
            ColorHex.ToHex(dark),
            ColorHex.ToHex(Rgba.Mix(dark, black, 0.35)),
            ColorHex.ToHex(light),
            ColorHex.ToHex(Rgba.Mix(light, white, 0.35)));
    }

    /// <summary>
    /// Copies the preset into the global appearance settings. Per-Gridfinity overrides are left untouched.
    /// </summary>
    /// <param name="isDark">Whether the dark theme is in effect; picks the preset's dark or light surface. The theme mode itself is never changed.</param>
    public static void ApplyTo(AppConfig config, ThemePreset preset, bool isDark)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(preset);

        config.GlobalBackdrop = preset.Backdrop;
        config.GlobalOpacity = preset.Opacity;
        config.GlobalBackgroundStyle = preset.BackgroundStyle;
        config.GlobalBackgroundColorHex = isDark ? preset.DarkPrimaryHex : preset.LightPrimaryHex;
        config.GlobalGradientSecondaryHex = isDark ? preset.DarkSecondaryHex : preset.LightSecondaryHex;
    }
}
