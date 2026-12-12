using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Theming;

/// <param name="IsDark">Whether the dark theme is active.</param>
/// <param name="SupportsSystemBackdrop">Whether the OS renders Mica/Acrylic/Tabbed blur behind the window (Windows 11 22H2+).</param>
/// <param name="SystemAccent">The OS accent colour, used when no explicit accent is configured.</param>
public sealed record ThemeContext(bool IsDark, bool SupportsSystemBackdrop, Rgba SystemAccent);

/// <summary>
/// Every colour a Gridfinity surface needs. UI layers convert these to their own brush types.
/// </summary>
public sealed record GridfinityPalette(
    Rgba Background,
    Rgba? BackgroundGradientEnd,
    Rgba Foreground,
    Rgba ForegroundMuted,
    Rgba Accent,
    Rgba HeaderTint,
    Rgba Divider,
    Rgba BorderIdle,
    Rgba BorderHover,
    Rgba TileHover,
    Rgba TileHoverBorder,
    Rgba TileSelected,
    Rgba LabelPill,
    bool UseTextShadow,
    Rgba DropOverlay);

public static class PaletteBuilder
{
    private static readonly Rgba DarkBackground = new(28, 33, 43);
    private static readonly Rgba DarkBackground2 = new(17, 22, 31);
    private static readonly Rgba LightBackground = new(245, 248, 252);
    private static readonly Rgba LightBackground2 = new(228, 236, 247);
    private static readonly Rgba DarkForeground = new(246, 248, 252);
    private static readonly Rgba LightForeground = new(17, 24, 39);

    // Label pills behind item names on Clear Glass. Alphas are chosen so text keeps >= 4.5:1 contrast
    // even over a pure white (dark theme) or pure black (light theme) wallpaper.
    private static readonly Rgba DarkLabelPill = new(14, 18, 26, 176);
    private static readonly Rgba LightLabelPill = new(248, 250, 253, 182);

    /// <summary>The text colour used for the given theme.</summary>
    private const double MinSurfaceContrast = 4.5;

    public static Rgba ForegroundFor(bool isDark) => isDark ? DarkForeground : LightForeground;

    public static GridfinityPalette Build(ResolvedAppearance appearance, ThemeContext context)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(context);

        var isDark = context.IsDark;
        var isClearGlass = appearance.Backdrop == BackdropMaterial.ClearGlass;
        var alpha = BackgroundAlpha(appearance, context.SupportsSystemBackdrop);

        var primary = ColorHex.ParseOrDefault(appearance.PrimaryHex, isDark ? DarkBackground : LightBackground);
        var secondary = ColorHex.ParseOrDefault(appearance.SecondaryHex, isDark ? DarkBackground2 : LightBackground2);
        var accent = ColorHex.ParseOrDefault(appearance.AccentHex, context.SystemAccent).WithAlpha(255);
        var fg = ForegroundFor(isDark);

        // A surface chosen for the other theme (for example a preset applied before the theme was switched)
        // would put dark text on dark or light on light: shift it toward the theme's base just enough to read.
        var themeBase = isDark ? new Rgba(0, 0, 0) : new Rgba(255, 255, 255);
        primary = Rgba.EnsureContrast(primary.WithAlpha(255), fg, MinSurfaceContrast, themeBase);
        secondary = Rgba.EnsureContrast(secondary.WithAlpha(255), fg, MinSurfaceContrast, themeBase);

        var headerTint = isClearGlass
            ? (isDark ? new Rgba(16, 20, 28, 135) : new Rgba(248, 250, 253, 165))
            : (isDark ? new Rgba(255, 255, 255, 24) : new Rgba(255, 255, 255, 95));

        return new GridfinityPalette(
            Background: primary.WithAlpha(alpha),
            BackgroundGradientEnd: appearance.BackgroundStyle == BackgroundStyleMode.SubtleGradient ? secondary.WithAlpha(alpha) : null,
            Foreground: fg,
            ForegroundMuted: fg.WithAlpha(185),
            Accent: accent,
            HeaderTint: headerTint,
            Divider: isDark ? new Rgba(255, 255, 255, 46) : new Rgba(15, 23, 42, 42),
            BorderIdle: isDark ? new Rgba(255, 255, 255, 52) : new Rgba(15, 23, 42, 46),
            BorderHover: accent.WithAlpha(195),
            TileHover: isDark ? new Rgba(255, 255, 255, 48) : new Rgba(0, 0, 0, 36),
            TileHoverBorder: accent.WithAlpha(120),
            TileSelected: accent.WithAlpha(56),
            LabelPill: isClearGlass ? (isDark ? DarkLabelPill : LightLabelPill) : default,
            UseTextShadow: isClearGlass,
            DropOverlay: accent.WithAlpha(40));
    }

    private static byte BackgroundAlpha(ResolvedAppearance a, bool supportsSystemBackdrop)
    {
        var isDwmMaterial = a.Backdrop is BackdropMaterial.Mica or BackdropMaterial.Acrylic or BackdropMaterial.Tabbed;

        if (a.Backdrop == BackdropMaterial.ClearGlass)
            return ClampRound(Math.Min(a.Opacity, 0.35) * 255.0, 8, 120);
        if (a.BackgroundStyle == BackgroundStyleMode.Solid)
            return 255;
        if (isDwmMaterial && supportsSystemBackdrop)
            return ClampRound(a.Opacity * 155.0, 12, 180);
        return ClampRound(a.Opacity * 255.0, 14, 255);
    }

    private static byte ClampRound(double value, int min, int max) =>
        (byte)Math.Clamp((int)Math.Round(value), min, max);
}
