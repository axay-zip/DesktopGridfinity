using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Services;

public static class ScreenCoordinateService
{
    public const double DefaultMinGridfinityWidth = 170.0;
    public const double DefaultMinGridfinityHeight = 110.0;

    public static string ComputeTopologyKey(IReadOnlyList<MonitorDescriptor> monitors)
    {
        if (monitors.Count == 0)
            return "default";

        var ordered = monitors
            .OrderBy(m => m.IsPrimary ? 0 : 1)
            .ThenBy(m => m.EdidHash, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.DeviceName, StringComparer.OrdinalIgnoreCase)
            .Select(m => $"{m.EdidHash}:{(int)Math.Round(m.WorkingArea.Width)}x{(int)Math.Round(m.WorkingArea.Height)}@{m.DpiScale:F2}");

        return string.Join("|", ordered);
    }

    public static MonitorDescriptor? FindBestMonitor(
        string? deviceName,
        string? edidHash,
        IReadOnlyList<MonitorDescriptor> monitors)
    {
        if (monitors.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(edidHash))
        {
            var byEdid = monitors.FirstOrDefault(m =>
                string.Equals(m.EdidHash, edidHash, StringComparison.OrdinalIgnoreCase));
            if (byEdid is not null)
                return byEdid;
        }

        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            var byDevice = monitors.FirstOrDefault(m =>
                string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
            if (byDevice is not null)
                return byDevice;
        }

        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
    }

    public static NormalizedRect ToNormalized(ScreenRect rect, ScreenRect workingArea)
    {
        if (workingArea.Width <= 1 || workingArea.Height <= 1)
            return NormalizedRect.Default;

        var w = Math.Clamp(rect.Width / workingArea.Width, 0.05, 1.0);
        var h = Math.Clamp(rect.Height / workingArea.Height, 0.05, 1.0);
        var x = Math.Clamp((rect.Left - workingArea.Left) / workingArea.Width, 0.0, 1.0 - w);
        var y = Math.Clamp((rect.Top - workingArea.Top) / workingArea.Height, 0.0, 1.0 - h);

        return new NormalizedRect(
            Math.Round(x, 5),
            Math.Round(y, 5),
            Math.Round(w, 5),
            Math.Round(h, 5));
    }

    public static ScreenRect FromNormalized(
        NormalizedRect normalized,
        ScreenRect workingArea,
        double minWidth = DefaultMinGridfinityWidth,
        double minHeight = DefaultMinGridfinityHeight)
    {
        var safeMinW = Math.Min(minWidth, workingArea.Width);
        var safeMinH = Math.Min(minHeight, workingArea.Height);

        var width = Math.Clamp(normalized.Width * workingArea.Width, safeMinW, workingArea.Width);
        var height = Math.Clamp(normalized.Height * workingArea.Height, safeMinH, workingArea.Height);

        var maxLeft = workingArea.Right - width;
        var maxTop = workingArea.Bottom - height;

        var left = Math.Clamp(workingArea.Left + (normalized.X * workingArea.Width), workingArea.Left, maxLeft);
        var top = Math.Clamp(workingArea.Top + (normalized.Y * workingArea.Height), workingArea.Top, maxTop);

        return new ScreenRect(Math.Round(left), Math.Round(top), Math.Round(width), Math.Round(height));
    }

    public static ScreenRect ApplyMagneticSnap(
        ScreenRect candidate,
        ScreenRect workingArea,
        IReadOnlyList<ScreenRect> neighbors,
        bool snapToEdges = true,
        bool snapToNeighbors = true,
        double threshold = 12.0)
    {
        var left = candidate.Left;
        var top = candidate.Top;
        var width = Math.Min(candidate.Width, workingArea.Width);
        var height = Math.Min(candidate.Height, workingArea.Height);

        var bestDx = 0.0;
        var minAbsDx = threshold + 1e-6;
        var bestDy = 0.0;
        var minAbsDy = threshold + 1e-6;

        void ConsiderX(double targetLeft)
        {
            var dx = targetLeft - left;
            var abs = Math.Abs(dx);
            if (abs <= threshold && abs < minAbsDx)
            {
                minAbsDx = abs;
                bestDx = dx;
            }
        }

        void ConsiderY(double targetTop)
        {
            var dy = targetTop - top;
            var abs = Math.Abs(dy);
            if (abs <= threshold && abs < minAbsDy)
            {
                minAbsDy = abs;
                bestDy = dy;
            }
        }

        if (snapToEdges)
        {
            ConsiderX(workingArea.Left);
            ConsiderX(workingArea.Right - width);
            ConsiderY(workingArea.Top);
            ConsiderY(workingArea.Bottom - height);
        }

        if (snapToNeighbors && neighbors.Count > 0)
        {
            const double gap = 8.0;
            foreach (var n in neighbors)
            {
                ConsiderX(n.Left);
                ConsiderX(n.Right + gap);
                ConsiderX(n.Left - gap - width);

                ConsiderY(n.Top);
                ConsiderY(n.Bottom + gap);
                ConsiderY(n.Top - gap - height);
            }
        }

        left = Math.Clamp(left + bestDx, workingArea.Left, workingArea.Right - width);
        top = Math.Clamp(top + bestDy, workingArea.Top, workingArea.Bottom - height);

        return new ScreenRect(Math.Round(left), Math.Round(top), Math.Round(width), Math.Round(height));
    }

    public static int CalculateGridColumns(double contentWidth, IconSizeMode mode)
    {
        if (mode == IconSizeMode.CompactList)
            return 1;

        var tileWidth = mode switch
        {
            IconSizeMode.Small => 74.0,
            IconSizeMode.Medium => 92.0,
            IconSizeMode.Large => 116.0,
            _ => 92.0
        };

        return Math.Max(1, (int)Math.Floor(Math.Max(tileWidth, contentWidth) / tileWidth));
    }

    /// <summary>
    /// Width of one item tile for a body viewport of <paramref name="viewportWidth"/> DIPs.
    /// </summary>
    public static double CalculateTileWidth(double viewportWidth, IconSizeMode mode)
    {
        if (mode == IconSizeMode.CompactList)
            return Math.Max(120, viewportWidth - 4);

        var cols = CalculateGridColumns(viewportWidth, mode);
        return Math.Max(68, Math.Floor((viewportWidth - 2) / cols) - 4);
    }
}
