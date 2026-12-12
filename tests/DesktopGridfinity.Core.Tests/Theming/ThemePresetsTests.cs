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
}
