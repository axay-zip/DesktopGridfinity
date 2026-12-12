using System.Windows;
using System.Windows.Media;
using DesktopGridfinity.Core.Theming;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using SystemColors = System.Windows.SystemColors;

namespace DesktopGridfinity.App.Themes;

/// <summary>
/// Publishes a <see cref="GridfinityPalette"/> as frozen brushes under the <c>Gf.*</c> resource keys of one element,
/// so XAML can bind with <c>{DynamicResource Gf.*}</c>. In Windows High Contrast mode the system colours are used instead.
/// </summary>
public static class PaletteResources
{
    public const string Background = "Gf.Background";
    public const string Foreground = "Gf.Foreground";
    public const string ForegroundMuted = "Gf.ForegroundMuted";
    public const string Accent = "Gf.Accent";
    public const string HeaderTint = "Gf.HeaderTint";
    public const string Divider = "Gf.Divider";
    public const string BorderIdle = "Gf.BorderIdle";
    public const string BorderHover = "Gf.BorderHover";
    public const string TileHover = "Gf.TileHover";
    public const string TileHoverBorder = "Gf.TileHoverBorder";
    public const string TileSelected = "Gf.TileSelected";
    public const string LabelPill = "Gf.LabelPill";
    public const string DropOverlay = "Gf.DropOverlay";
    public const string UseTextShadow = "Gf.UseTextShadow";

    public static Color ToColor(this Rgba c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    public static void Apply(FrameworkElement target, GridfinityPalette p)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(p);

        var r = target.Resources;
        if (SystemParameters.HighContrast)
        {
            r[Background] = SystemColors.WindowBrush;
            r[Foreground] = SystemColors.WindowTextBrush;
            r[ForegroundMuted] = SystemColors.GrayTextBrush;
            r[Accent] = SystemColors.HighlightBrush;
            r[HeaderTint] = SystemColors.WindowBrush;
            r[Divider] = SystemColors.WindowTextBrush;
            r[BorderIdle] = SystemColors.WindowTextBrush;
            r[BorderHover] = SystemColors.HighlightBrush;
            r[TileHover] = SystemColors.HighlightBrush;
            r[TileHoverBorder] = SystemColors.HighlightTextBrush;
            r[TileSelected] = SystemColors.HighlightBrush;
            r[LabelPill] = System.Windows.Media.Brushes.Transparent;
            r[DropOverlay] = SystemColors.HighlightBrush;
            r[UseTextShadow] = false;
            return;
        }

        r[Background] = p.BackgroundGradientEnd is { } end
            ? Freeze(new LinearGradientBrush(p.Background.ToColor(), end.ToColor(), 45.0))
            : Solid(p.Background);
        r[Foreground] = Solid(p.Foreground);
        r[ForegroundMuted] = Solid(p.ForegroundMuted);
        r[Accent] = Solid(p.Accent);
        r[HeaderTint] = Solid(p.HeaderTint);
        r[Divider] = Solid(p.Divider);
        r[BorderIdle] = Solid(p.BorderIdle);
        r[BorderHover] = Solid(p.BorderHover);
        r[TileHover] = Solid(p.TileHover);
        r[TileHoverBorder] = Solid(p.TileHoverBorder);
        r[TileSelected] = Solid(p.TileSelected);
        r[LabelPill] = Solid(p.LabelPill);
        r[DropOverlay] = Solid(p.DropOverlay);
        r[UseTextShadow] = p.UseTextShadow;
    }

    private static Brush Solid(Rgba c) => Freeze(new SolidColorBrush(c.ToColor()));

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }
}
