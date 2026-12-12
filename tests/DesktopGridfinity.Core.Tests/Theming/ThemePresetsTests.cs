using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class ThemePresetsTests
{
    private static ThemePreset Preset(string id) => ThemePresets.All.Single(p => p.Id == id);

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
            Assert.True(ColorHex.TryParse(p.DarkPrimaryHex, out _));
            Assert.True(ColorHex.TryParse(p.DarkSecondaryHex, out _));
            Assert.True(ColorHex.TryParse(p.LightPrimaryHex, out _));
            Assert.True(ColorHex.TryParse(p.LightSecondaryHex, out _));
        });
    }

    [Fact]
    public void Midnight_KeepsItsOriginalDarkColours()
    {
        var midnight = Preset("midnight");
        Assert.Equal("#0B1020", midnight.DarkPrimaryHex);
        Assert.Equal("#1A1F3A", midnight.DarkSecondaryHex);
        Assert.Equal(BackdropMaterial.Mica, midnight.Backdrop);
        Assert.Equal(0.92, midnight.Opacity);
        Assert.Equal(BackgroundStyleMode.SubtleGradient, midnight.BackgroundStyle);
    }

    [Fact]
    public void ApplyTo_SetsGlobalFields()
    {
        const string lightPrimary = "#F7F5F0", lightSecondary = "#ECE8DF"; // Paper's original colours
        var cfg = new AppConfig();

        ThemePresets.ApplyTo(cfg, Preset("paper"), isDark: false);

        Assert.Equal(BackdropMaterial.Mica, cfg.GlobalBackdrop);
        Assert.Equal(0.95, cfg.GlobalOpacity);
        Assert.Equal(BackgroundStyleMode.Solid, cfg.GlobalBackgroundStyle);
        Assert.Equal(lightPrimary, cfg.GlobalBackgroundColorHex);
        Assert.Equal(lightSecondary, cfg.GlobalGradientSecondaryHex);
    }

    [Theory]
    [InlineData(AppThemeMode.Light, false)]
    [InlineData(AppThemeMode.Dark, true)]
    [InlineData(AppThemeMode.System, true)]
    [InlineData(AppThemeMode.System, false)]
    public void ApplyTo_NeverChangesThemeMode(AppThemeMode mode, bool isDark)
    {
        foreach (var preset in ThemePresets.All)
        {
            var cfg = new AppConfig { ThemeMode = mode };
            ThemePresets.ApplyTo(cfg, preset, isDark);
            Assert.Equal(mode, cfg.ThemeMode);
        }
    }

    [Fact]
    public void ApplyTo_PicksTheVariantForTheCurrentTheme()
    {
        var cfg = new AppConfig();
        var midnight = Preset("midnight");

        ThemePresets.ApplyTo(cfg, midnight, isDark: true);
        Assert.Equal(midnight.DarkPrimaryHex, cfg.GlobalBackgroundColorHex);

        ThemePresets.ApplyTo(cfg, midnight, isDark: false);
        Assert.Equal(midnight.LightPrimaryHex, cfg.GlobalBackgroundColorHex);
        Assert.Equal(midnight.LightSecondaryHex, cfg.GlobalGradientSecondaryHex);
    }

    [Fact]
    public void ApplyTo_DoesNotTouchGridfinityOverrides()
    {
        var g = new GridfinityConfig
        {
            Appearance = new GridfinityAppearance { OverrideGlobal = true, Backdrop = BackdropMaterial.ClearGlass, BackgroundColorHex = "#123456" }
        };
        var cfg = new AppConfig { Gridfinities = [g] };

        ThemePresets.ApplyTo(cfg, Preset("midnight"), isDark: true);

        Assert.True(g.Appearance.OverrideGlobal);
        Assert.Equal(BackdropMaterial.ClearGlass, g.Appearance.Backdrop);
        Assert.Equal("#123456", g.Appearance.BackgroundColorHex);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyTo_SurfaceContrastsWithThemeText_ForEveryPreset(bool isDark)
    {
        var text = PaletteBuilder.ForegroundFor(isDark);
        foreach (var preset in ThemePresets.All)
        {
            var cfg = new AppConfig();
            ThemePresets.ApplyTo(cfg, preset, isDark);

            var surface = ColorHex.ParseOrDefault(cfg.GlobalBackgroundColorHex, new Rgba(128, 128, 128));
            Assert.True(Rgba.ContrastRatio(surface, text) >= 4.5,
                $"{preset.Id} ({(isDark ? "dark" : "light")}): {cfg.GlobalBackgroundColorHex} contrast {Rgba.ContrastRatio(surface, text):0.0}");
        }
    }

    [Fact]
    public void FromWallpaper_HasWallpaperIdentity()
    {
        var preset = ThemePresets.FromWallpaper(new Rgba(0x40, 0x80, 0xC0));
        Assert.Equal("wallpaper", preset.Id);
        Assert.Equal("Match Wallpaper", preset.DisplayName);
        Assert.Equal(BackdropMaterial.Acrylic, preset.Backdrop);
        Assert.Equal(BackgroundStyleMode.SubtleGradient, preset.BackgroundStyle);
    }

    [Theory]
    [InlineData("#4080C0")]
    [InlineData("#FFFFFF")]
    [InlineData("#000000")]
    [InlineData("#F2D21B")]   // saturated yellow
    [InlineData("#7A1E1E")]   // deep red
    public void FromWallpaper_BothVariantsStayReadable(string dominantHex)
    {
        var preset = ThemePresets.FromWallpaper(ColorHex.ParseOrDefault(dominantHex, default));

        foreach (var isDark in new[] { true, false })
        {
            var text = PaletteBuilder.ForegroundFor(isDark);
            var primary = ColorHex.ParseOrDefault(isDark ? preset.DarkPrimaryHex : preset.LightPrimaryHex, default);
            var secondary = ColorHex.ParseOrDefault(isDark ? preset.DarkSecondaryHex : preset.LightSecondaryHex, default);
            Assert.True(Rgba.ContrastRatio(primary, text) >= 7.0, $"{dominantHex} primary ({isDark})");
            Assert.True(Rgba.ContrastRatio(secondary, text) >= 7.0, $"{dominantHex} secondary ({isDark})");
        }
    }

    [Fact]
    public void FromWallpaper_KeepsVisibleHue()
    {
        // The old rule (75 % toward black) turned #4080C0 into #102030: nearly indistinguishable from Frosted.
        var preset = ThemePresets.FromWallpaper(new Rgba(0x40, 0x80, 0xC0));
        var dark = ColorHex.ParseOrDefault(preset.DarkPrimaryHex, default);
        var light = ColorHex.ParseOrDefault(preset.LightPrimaryHex, default);

        Assert.True(dark.B > dark.G && dark.G > dark.R, preset.DarkPrimaryHex);
        Assert.True(light.B > light.G && light.G > light.R, preset.LightPrimaryHex);
        Assert.True(dark.B >= 0x40, $"dark variant too close to black: {preset.DarkPrimaryHex}");
    }
}
