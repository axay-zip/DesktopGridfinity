using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class ThemePresetsTests
{
    [Fact]
    public void All_ContainsTheFourNamedPresets()
    {
        Assert.Equal(new[] { "frosted", "midnight", "paper", "clear" }, ThemePresets.All.Select(p => p.Id));
    }

    [Fact]
    public void All_HasUniqueIds()
    {
        Assert.Equal(ThemePresets.All.Count, ThemePresets.All.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public void All_HexValuesParse()
    {
        Assert.All(ThemePresets.All, p =>
        {
            Assert.True(ColorHex.TryParse(p.PrimaryHex, out _));
            Assert.True(ColorHex.TryParse(p.SecondaryHex, out _));
        });
    }

    [Fact]
    public void Midnight_HasExactValues()
    {
        Assert.Equal(
            new ThemePreset("midnight", "Midnight", BackdropMaterial.Mica, 0.92, BackgroundStyleMode.SubtleGradient, "#0B1020", "#1A1F3A", AppThemeMode.Dark),
            ThemePresets.All.Single(p => p.Id == "midnight"));
    }

    [Fact]
    public void ApplyTo_SetsGlobalFields()
    {
        var cfg = new AppConfig();
        var paper = ThemePresets.All.Single(p => p.Id == "paper");

        ThemePresets.ApplyTo(cfg, paper);

        Assert.Equal(BackdropMaterial.Mica, cfg.GlobalBackdrop);
        Assert.Equal(0.95, cfg.GlobalOpacity);
        Assert.Equal(BackgroundStyleMode.Solid, cfg.GlobalBackgroundStyle);
        Assert.Equal("#F7F5F0", cfg.GlobalBackgroundColorHex);
        Assert.Equal("#ECE8DF", cfg.GlobalGradientSecondaryHex);
        Assert.Equal(AppThemeMode.Light, cfg.ThemeMode);
    }

    [Fact]
    public void ApplyTo_LeavesThemeModeWhenPresetThemeIsNull()
    {
        var cfg = new AppConfig { ThemeMode = AppThemeMode.Light };

        ThemePresets.ApplyTo(cfg, ThemePresets.All.Single(p => p.Id == "frosted"));

        Assert.Equal(AppThemeMode.Light, cfg.ThemeMode);
    }

    [Fact]
    public void ApplyTo_DoesNotTouchGridfinityOverrides()
    {
        var g = new GridfinityConfig
        {
            Appearance = new GridfinityAppearance { OverrideGlobal = true, Backdrop = BackdropMaterial.ClearGlass, BackgroundColorHex = "#123456" }
        };
        var cfg = new AppConfig { Gridfinities = [g] };

        ThemePresets.ApplyTo(cfg, ThemePresets.All.Single(p => p.Id == "midnight"));

        Assert.True(g.Appearance.OverrideGlobal);
        Assert.Equal(BackdropMaterial.ClearGlass, g.Appearance.Backdrop);
        Assert.Equal("#123456", g.Appearance.BackgroundColorHex);
    }

    [Fact]
    public void FromWallpaper_Dark_MixesTowardBlack()
    {
        var preset = ThemePresets.FromWallpaper(new Rgba(0x40, 0x80, 0xC0), isDark: true);
        Assert.Equal("wallpaper", preset.Id);
        Assert.Equal("Match Wallpaper", preset.DisplayName);
        Assert.Equal(BackdropMaterial.Acrylic, preset.Backdrop);
        Assert.Equal(0.78, preset.Opacity);
        Assert.Equal(BackgroundStyleMode.SubtleGradient, preset.BackgroundStyle);
        Assert.Null(preset.ThemeMode);
        Assert.Equal("#102030", preset.PrimaryHex);
        Assert.Equal("#080F17", preset.SecondaryHex);
    }

    [Fact]
    public void FromWallpaper_Light_MixesTowardWhite()
    {
        var preset = ThemePresets.FromWallpaper(new Rgba(0x40, 0x80, 0xC0), isDark: false);
        Assert.Equal("#CFDFEF", preset.PrimaryHex);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyTo_SurfaceContrastsWithThemeText_ForEveryPreset(bool isDark)
    {
        // Text colours used by PaletteBuilder for each theme.
        var text = isDark ? new Rgba(246, 248, 252) : new Rgba(17, 24, 39);

        foreach (var preset in ThemePresets.All)
        {
            if (preset.ThemeMode is { } forced && (forced == AppThemeMode.Dark) != isDark)
                continue; // The preset switches theme itself; the other case cannot occur.

            var config = new AppConfig { ThemeMode = isDark ? AppThemeMode.Dark : AppThemeMode.Light };
            ThemePresets.ApplyTo(config, preset, isDark);

            var surface = ColorHex.ParseOrDefault(config.GlobalBackgroundColorHex, new Rgba(128, 128, 128));
            Assert.True(Rgba.ContrastRatio(surface, text) >= 4.5,
                $"{preset.Id} in {(isDark ? "dark" : "light")} theme: surface {config.GlobalBackgroundColorHex} has contrast {Rgba.ContrastRatio(surface, text):0.0}");
        }
    }
}
