using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Services;

/// <summary>Where a Gridfinity window goes, in physical pixels on a given monitor.</summary>
public sealed record Placement(MonitorDescriptor Monitor, ScreenRect PhysicalRect);

/// <summary>
/// Window layout rules shared by every app: snapping, monitor assignment, new-Gridfinity placement and
/// per-topology layout profiles. (Moved unchanged from the WPF GridfinityCoordinator.)
/// </summary>
public static class LayoutEngine
{
    /// <summary>
    /// Picks the monitor under the window centre (else the stored monitor), clamps to the minimum size and the working
    /// area (height is left alone when rolled up), applies magnetic snapping and stores the result in
    /// <paramref name="gridfinity"/>. Returns null, changing nothing, when there are no monitors.
    /// </summary>
    public static Placement? SnapAndCommit(
        AppConfig config,
        GridfinityConfig gridfinity,
        ScreenRect currentPhysical,
        IReadOnlyList<ScreenRect> neighborsPhysical,
        IReadOnlyList<MonitorDescriptor> monitors)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(gridfinity);
        ArgumentNullException.ThrowIfNull(neighborsPhysical);
        ArgumentNullException.ThrowIfNull(monitors);

        var rect = currentPhysical;
        var centerX = rect.Left + (rect.Width / 2.0);
        var centerY = rect.Top + (rect.Height / 2.0);
        var targetMonitor = monitors.FirstOrDefault(m =>
            centerX >= m.WorkingArea.Left && centerX <= m.WorkingArea.Right &&
            centerY >= m.WorkingArea.Top && centerY <= m.WorkingArea.Bottom)
            ?? ScreenCoordinateService.FindBestMonitor(gridfinity.MonitorDeviceName, gridfinity.MonitorEdidHash, monitors);

        if (targetMonitor is null)
            return null;

        var snapThresholdPx = config.SnapDistanceDip * targetMonitor.DpiScale;
        var minW = ScreenCoordinateService.DefaultMinGridfinityWidth * targetMonitor.DpiScale;
        var minH = ScreenCoordinateService.DefaultMinGridfinityHeight * targetMonitor.DpiScale;

        var clampedWidth = Math.Max(minW, Math.Min(rect.Width, targetMonitor.WorkingArea.Width));
        var clampedHeight = gridfinity.IsRolledUp
            ? rect.Height
            : Math.Max(minH, Math.Min(rect.Height, targetMonitor.WorkingArea.Height));

        var snapped = ScreenCoordinateService.ApplyMagneticSnap(
            new ScreenRect(rect.Left, rect.Top, clampedWidth, clampedHeight),
            targetMonitor.WorkingArea,
            neighborsPhysical,
            config.SnapToEdges,
            config.SnapToNeighbors,
            snapThresholdPx);

        gridfinity.MonitorDeviceName = targetMonitor.DeviceName;
        gridfinity.MonitorEdidHash = targetMonitor.EdidHash;

        var heightForNorm = gridfinity.IsRolledUp
            ? gridfinity.NormalizedBounds.Height * targetMonitor.WorkingArea.Height
            : snapped.Height;

        gridfinity.NormalizedBounds = ScreenCoordinateService.ToNormalized(
            new ScreenRect(snapped.Left, snapped.Top, snapped.Width, heightForNorm),
            targetMonitor.WorkingArea);

        return new Placement(targetMonitor, snapped);
    }

    /// <summary>Where a Gridfinity opens: its stored monitor (or the best match) and its normalised bounds.</summary>
    public static Placement? ComputeInitialPlacement(GridfinityConfig gridfinity, IReadOnlyList<MonitorDescriptor> monitors)
    {
        ArgumentNullException.ThrowIfNull(gridfinity);
        ArgumentNullException.ThrowIfNull(monitors);

        var monitor = ScreenCoordinateService.FindBestMonitor(gridfinity.MonitorDeviceName, gridfinity.MonitorEdidHash, monitors);
        if (monitor is null)
            return null;

        var physicalRect = ScreenCoordinateService.FromNormalized(
            gridfinity.NormalizedBounds,
            monitor.WorkingArea,
            ScreenCoordinateService.DefaultMinGridfinityWidth * monitor.DpiScale,
            ScreenCoordinateService.DefaultMinGridfinityHeight * monitor.DpiScale);

        return new Placement(monitor, physicalRect);
    }

    /// <summary>Creates a cascaded Gridfinity on the primary monitor and appends it to <paramref name="config"/>.</summary>
    public static GridfinityConfig CreateNewGridfinity(AppConfig config, IReadOnlyList<MonitorDescriptor> monitors)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(monitors);

        var primary = monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();
        var offset = (config.Gridfinities.Count % 6) * 0.035;
        var gridfinity = new GridfinityConfig
        {
            Title = $"Gridfinity {config.Gridfinities.Count + 1}",
            MonitorDeviceName = primary?.DeviceName ?? string.Empty,
            MonitorEdidHash = primary?.EdidHash ?? string.Empty,
            ActiveResizeEdge = ResizeEdge.Right,
            NormalizedBounds = new NormalizedRect(
                Math.Min(0.65, 0.28 + offset),
                Math.Min(0.55, 0.08 + offset),
                0.24,
                0.38)
        };

        config.Gridfinities.Add(gridfinity);
        return gridfinity;
    }

    /// <summary>Remembers every Gridfinity's placement for the current monitor arrangement.</summary>
    public static void CaptureTopologyProfile(AppConfig config, IReadOnlyList<MonitorDescriptor> monitors)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(monitors);

        var key = ScreenCoordinateService.ComputeTopologyKey(monitors);
        config.MonitorProfiles[key] = config.Gridfinities.Select(g => new GridfinityLayoutSnapshot
        {
            GridfinityId = g.Id,
            MonitorDeviceName = g.MonitorDeviceName,
            MonitorEdidHash = g.MonitorEdidHash,
            NormalizedBounds = g.NormalizedBounds
        }).ToList();
    }

    /// <summary>Restores the placements remembered for this monitor arrangement. Returns false when there are none.</summary>
    public static bool ApplyTopologyProfile(AppConfig config, IReadOnlyList<MonitorDescriptor> monitors)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(monitors);

        var key = ScreenCoordinateService.ComputeTopologyKey(monitors);
        if (!config.MonitorProfiles.TryGetValue(key, out var snapshots))
            return false;

        foreach (var snap in snapshots)
        {
            var gridfinity = config.Gridfinities.FirstOrDefault(g => g.Id == snap.GridfinityId);
            if (gridfinity is null) continue;
            gridfinity.MonitorDeviceName = snap.MonitorDeviceName;
            gridfinity.MonitorEdidHash = snap.MonitorEdidHash;
            gridfinity.NormalizedBounds = snap.NormalizedBounds;
        }
        return true;
    }
}
