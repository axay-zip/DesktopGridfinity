using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class AppearanceResolverTests
{
    private static AppConfig Global() => new()
    {
        GlobalBackdrop = BackdropMaterial.Acrylic,
        GlobalOpacity = 0.78,
        GlobalBackgroundStyle = BackgroundStyleMode.TintedGlass,
        GlobalBackgroundColorHex = "#1C212B",
        GlobalGradientSecondaryHex = "#11161F",
        GlobalIconSize = IconSizeMode.Medium,
        SyncWindowsAccent = true,
        CustomAccentHex = "#00B7C3"
    };

    [Fact]
    public void Resolve_IgnoresOverrideFieldsWhenOverrideGlobalIsFalse()
    {
        var g = new GridfinityConfig
        {
            Appearance = new GridfinityAppearance
            {
                OverrideGlobal = false,
                Backdrop = BackdropMaterial.Mica,
                Opacity = 0.2,
                AccentColorHex = "#FF0000"
            }
        };

        var r = AppearanceResolver.Resolve(Global(), g);

        Assert.Equal(BackdropMaterial.Acrylic, r.Backdrop);
        Assert.Equal(0.78, r.Opacity);
        Assert.Null(r.AccentHex);
    }

    [Fact]
    public void Resolve_UsesOverrideFieldsWhenOverrideGlobalIsTrue()
    {
        var g = new GridfinityConfig
        {
            Appearance = new GridfinityAppearance
            {
                OverrideGlobal = true,
                Backdrop = BackdropMaterial.ClearGlass,
                Opacity = 0.3,
                BackgroundStyle = BackgroundStyleMode.Solid,
                BackgroundColorHex = "#FFFFFF",
                GradientSecondaryHex = "#000000",
                IconSize = IconSizeMode.Large
            }
        };

        var r = AppearanceResolver.Resolve(Global(), g);

        Assert.Equal(
            new ResolvedAppearance(BackdropMaterial.ClearGlass, 0.3, BackgroundStyleMode.Solid, "#FFFFFF", "#000000", null, IconSizeMode.Large),
            r);
    }

    [Fact]
    public void Resolve_FallsBackPerFieldWhenOverrideFieldIsNull()
    {
        var g = new GridfinityConfig
        {
            Appearance = new GridfinityAppearance { OverrideGlobal = true, Opacity = 0.5, BackgroundColorHex = "  " }
        };

        var r = AppearanceResolver.Resolve(Global(), g);

        Assert.Equal(0.5, r.Opacity);
        Assert.Equal(BackdropMaterial.Acrylic, r.Backdrop);
        Assert.Equal("#1C212B", r.PrimaryHex);
        Assert.Equal(IconSizeMode.Medium, r.IconSize);
    }

    [Fact]
    public void Resolve_UsesOverrideAccentEvenWhenSyncingSystemAccent()
    {
        var g = new GridfinityConfig
        {
            Appearance = new GridfinityAppearance { OverrideGlobal = true, AccentColorHex = "#FF0000" }
        };

        Assert.Equal("#FF0000", AppearanceResolver.Resolve(Global(), g).AccentHex);
    }

    [Fact]
    public void Resolve_AccentIsNullWhenSyncingSystemAccentWithoutOverride()
    {
        Assert.Null(AppearanceResolver.Resolve(Global(), new GridfinityConfig()).AccentHex);
    }

    [Fact]
    public void Resolve_AccentIsCustomHexWhenNotSyncing()
    {
        var cfg = Global();
        cfg.SyncWindowsAccent = false;

        Assert.Equal("#00B7C3", AppearanceResolver.Resolve(cfg, new GridfinityConfig()).AccentHex);
    }
}
