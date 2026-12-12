using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Theming;

/// <summary>
/// A named global appearance. <see cref="ThemeMode"/> null means "leave the user's theme mode as it is";
/// such presets give <see cref="LightPrimaryHex"/>/<see cref="LightSecondaryHex"/> so the surface stays readable in the light theme.
/// </summary>
public sealed record ThemePreset(
    string Id,
    string DisplayName,
    BackdropMaterial Backdrop,
    double Opacity,
    BackgroundStyleMode BackgroundStyle,
    string PrimaryHex,
    string SecondaryHex,
    AppThemeMode? ThemeMode,
    string? LightPrimaryHex = null,
    string? LightSecondaryHex = null);

public static class ThemePresets
{
    public static IReadOnlyList<ThemePreset> All { get; } =
    [
        new("frosted", "Frosted", BackdropMaterial.Acrylic, 0.70, BackgroundStyleMode.TintedGlass, "#1C212B", "#11161F", null, "#F3F5F8", "#E6EAF0"),
        new("midnight", "Midnight", BackdropMaterial.Mica, 0.92, BackgroundStyleMode.SubtleGradient, "#0B1020", "#1A1F3A", AppThemeMode.Dark),
        new("paper", "Paper", BackdropMaterial.Mica, 0.95, BackgroundStyleMode.Solid, "#F7F5F0", "#ECE8DF", AppThemeMode.Light),
        new("clear", "Clear Glass", BackdropMaterial.ClearGlass, 0.25, BackgroundStyleMode.TintedGlass, "#10141C", "#10141C", null, "#F5F7FA", "#F5F7FA")
    ];

    /// <summary>
    /// A preset tinted from the wallpaper's dominant colour, darkened (dark theme) or lightened (light theme) so text stays readable.
    /// </summary>
    public static ThemePreset FromWallpaper(Rgba dominant, bool isDark)
    {
        var target = isDark ? new Rgba(0, 0, 0) : new Rgba(255, 255, 255);
        return new ThemePreset(
            "wallpaper",
            "Match Wallpaper",
            BackdropMaterial.Acrylic,
            0.78,
            BackgroundStyleMode.SubtleGradient,
            ColorHex.ToHex(Rgba.Mix(dominant, target, 0.75)),
            ColorHex.ToHex(Rgba.Mix(dominant, target, 0.88)),
            null);
    }

    /// <summary>
    /// Copies the preset into the global appearance settings. Per-Gridfinity overrides are left untouched.
    /// </summary>
    /// <param name="isDark">Whether the dark theme is in effect; picks the light surface colours for presets that keep the user's theme.</param>
    public static void ApplyTo(AppConfig config, ThemePreset preset, bool isDark = true)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(preset);

        config.GlobalBackdrop = preset.Backdrop;
        config.GlobalOpacity = preset.Opacity;
        config.GlobalBackgroundStyle = preset.BackgroundStyle;
        var useLight = preset.ThemeMode is null && !isDark && preset.LightPrimaryHex is not null;
        config.GlobalBackgroundColorHex = useLight ? preset.LightPrimaryHex! : preset.PrimaryHex;
        config.GlobalGradientSecondaryHex = useLight ? preset.LightSecondaryHex ?? preset.LightPrimaryHex! : preset.SecondaryHex;
        if (preset.ThemeMode is { } mode)
            config.ThemeMode = mode;
    }
}
