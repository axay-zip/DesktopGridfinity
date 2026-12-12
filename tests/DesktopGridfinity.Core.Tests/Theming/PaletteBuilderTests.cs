using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class PaletteBuilderTests
{
    private static readonly Rgba SystemBlue = new(0x00, 0x78, 0xD4);

    private static ThemeContext Ctx(bool isDark = true, bool supports = true) => new(isDark, supports, SystemBlue);

    private static ResolvedAppearance Look(
        BackdropMaterial backdrop = BackdropMaterial.Acrylic,
        double opacity = 0.78,
        BackgroundStyleMode style = BackgroundStyleMode.TintedGlass,
        string? primary = "#1C212B",
        string? secondary = "#11161F",
        string? accent = null)
        => new(backdrop, opacity, style, primary, secondary, accent, IconSizeMode.Medium);

    [Fact]
    public void Build_AcrylicWithSystemBackdrop_UsesDwmAlphaRule()
    {
        var p = PaletteBuilder.Build(Look(), Ctx());
        Assert.Equal(new Rgba(0x1C, 0x21, 0x2B, 121), p.Background);
    }

    [Fact]
    public void Build_DwmMaterialWithoutSystemBackdrop_UsesPlainAlphaRule()
    {
        var p = PaletteBuilder.Build(Look(), Ctx(supports: false));
        Assert.Equal(199, p.Background.A);
    }

    [Fact]
    public void Build_ClearGlass_CapsAlpha()
    {
        var p = PaletteBuilder.Build(Look(BackdropMaterial.ClearGlass, 0.9), Ctx());
        Assert.Equal(89, p.Background.A);
        Assert.True(p.UseTextShadow);
    }

    [Fact]
    public void Build_NonClearGlass_HasNoTextShadowAndTransparentPill()
    {
        var p = PaletteBuilder.Build(Look(), Ctx());
        Assert.False(p.UseTextShadow);
        Assert.Equal(0, p.LabelPill.A);
    }

    [Fact]
    public void Build_Solid_IsOpaque()
    {
        var p = PaletteBuilder.Build(Look(style: BackgroundStyleMode.Solid, opacity: 0.2), Ctx());
        Assert.Equal(255, p.Background.A);
    }

    [Fact]
    public void Build_GradientEndOnlyForSubtleGradient()
    {
        Assert.Null(PaletteBuilder.Build(Look(), Ctx()).BackgroundGradientEnd);

        var g = PaletteBuilder.Build(Look(style: BackgroundStyleMode.SubtleGradient), Ctx());
        Assert.Equal(new Rgba(0x11, 0x16, 0x1F, 121), g.BackgroundGradientEnd);
    }

    [Fact]
    public void Build_AccentUsesResolvedAccentHex()
    {
        var p = PaletteBuilder.Build(Look(accent: "#FF0000"), Ctx());
        Assert.Equal(new Rgba(255, 0, 0), p.Accent);
        Assert.Equal(new Rgba(255, 0, 0, 195), p.BorderHover);
        Assert.Equal(new Rgba(255, 0, 0, 120), p.TileHoverBorder);
        Assert.Equal(new Rgba(255, 0, 0, 56), p.TileSelected);
        Assert.Equal(new Rgba(255, 0, 0, 40), p.DropOverlay);
    }

    [Fact]
    public void Build_NoAccentHex_UsesSystemAccent()
    {
        Assert.Equal(SystemBlue, PaletteBuilder.Build(Look(), Ctx()).Accent);
    }

    [Fact]
    public void Build_InvalidPrimaryHex_FallsBackToThemeDefault()
    {
        var dark = PaletteBuilder.Build(Look(primary: "#12"), Ctx());
        Assert.Equal(new Rgba(28, 33, 43, 121), dark.Background);

        var light = PaletteBuilder.Build(Look(primary: null), Ctx(isDark: false));
        Assert.Equal(new Rgba(245, 248, 252, 121), light.Background);
    }

    [Theory]
    [InlineData(true, 246, 248, 252)]
    [InlineData(false, 17, 24, 39)]
    public void Build_ForegroundFollowsTheme(bool isDark, byte r, byte g, byte b)
    {
        var p = PaletteBuilder.Build(Look(), Ctx(isDark));
        Assert.Equal(new Rgba(r, g, b), p.Foreground);
        Assert.Equal(new Rgba(r, g, b, 185), p.ForegroundMuted);
    }

    [Fact]
    public void Build_KeepsLegacyChromeColours()
    {
        var dark = PaletteBuilder.Build(Look(), Ctx());
        Assert.Equal(new Rgba(255, 255, 255, 24), dark.HeaderTint);
        Assert.Equal(new Rgba(255, 255, 255, 46), dark.Divider);
        Assert.Equal(new Rgba(255, 255, 255, 52), dark.BorderIdle);
        Assert.Equal(new Rgba(255, 255, 255, 48), dark.TileHover);

        var lightGlass = PaletteBuilder.Build(Look(BackdropMaterial.ClearGlass), Ctx(isDark: false));
        Assert.Equal(new Rgba(248, 250, 253, 165), lightGlass.HeaderTint);
        Assert.Equal(new Rgba(15, 23, 42, 42), lightGlass.Divider);
        Assert.Equal(new Rgba(15, 23, 42, 46), lightGlass.BorderIdle);
        Assert.Equal(new Rgba(0, 0, 0, 36), lightGlass.TileHover);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Build_ClearGlass_LabelPillContrast_AtLeast4_5_OverWorstCaseWallpaper(bool isDark)
    {
        var p = PaletteBuilder.Build(Look(BackdropMaterial.ClearGlass, 0.25), Ctx(isDark));
        var worstWallpaper = isDark ? new Rgba(255, 255, 255) : new Rgba(0, 0, 0);
        Assert.True(Rgba.ContrastRatio(p.Foreground, p.LabelPill.CompositeOver(worstWallpaper)) >= 4.5);
    }

    [Theory]
    [InlineData(false, "#1C212B", "#11161F")]  // dark surface chosen, light theme active
    [InlineData(true, "#F7F5F0", "#ECE8DF")]   // light surface chosen, dark theme active
    public void Build_SurfaceUnreadableForTheme_IsAdjustedToReadable(bool isDark, string primary, string secondary)
    {
        var p = PaletteBuilder.Build(Look(primary: primary, secondary: secondary, style: BackgroundStyleMode.SubtleGradient), Ctx(isDark));

        Assert.True(Rgba.ContrastRatio(p.Background.WithAlpha(255), p.Foreground) >= 4.5);
        Assert.True(Rgba.ContrastRatio(p.BackgroundGradientEnd!.Value.WithAlpha(255), p.Foreground) >= 4.5);
    }

    [Fact]
    public void Build_ReadableSurface_IsUnchanged()
    {
        var p = PaletteBuilder.Build(Look(primary: "#1C212B"), Ctx(isDark: true));
        Assert.Equal(new Rgba(0x1C, 0x21, 0x2B), p.Background.WithAlpha(255));
    }
}
