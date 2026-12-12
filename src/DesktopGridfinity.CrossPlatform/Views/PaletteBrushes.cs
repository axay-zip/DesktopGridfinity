using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.CrossPlatform.Views;

/// <summary>Turns a Core palette into the Gf.* brushes the views bind to with DynamicResource.</summary>
public static class PaletteBrushes
{
    public static Color ToColor(Rgba c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    public static void Apply(IResourceDictionary resources, GridfinityPalette p)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(p);

        resources["Gf.Background"] = p.BackgroundGradientEnd is { } end
            ? new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(ToColor(p.Background), 0), new GradientStop(ToColor(end), 1) }
            }
            : new SolidColorBrush(ToColor(p.Background));
        resources["Gf.Foreground"] = Solid(p.Foreground);
        resources["Gf.ForegroundMuted"] = Solid(p.ForegroundMuted);
        resources["Gf.Accent"] = Solid(p.Accent);
        resources["Gf.HeaderTint"] = Solid(p.HeaderTint);
        resources["Gf.Divider"] = Solid(p.Divider);
        resources["Gf.Border"] = Solid(p.BorderIdle);
        resources["Gf.BorderHover"] = Solid(p.BorderHover);
        resources["Gf.TileHover"] = Solid(p.TileHover);
        resources["Gf.TileHoverBorder"] = Solid(p.TileHoverBorder);
        resources["Gf.TileSelected"] = Solid(p.TileSelected);
        resources["Gf.LabelPill"] = Solid(p.LabelPill);
        resources["Gf.DropOverlay"] = Solid(p.DropOverlay);
    }

    private static SolidColorBrush Solid(Rgba c) => new(ToColor(c));
}
