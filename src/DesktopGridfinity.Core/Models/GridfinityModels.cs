namespace DesktopGridfinity.Core.Models;

public sealed class GridfinityItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public bool IsFolder { get; set; }
    public string? CustomIconPath { get; set; }
    /// <summary>
    /// Stores the original Windows Desktop path when a shortcut/file was moved into Gridfinity.
    /// </summary>
    public string? OriginalDesktopPath { get; set; }
}

public sealed class GridfinityTab
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Shortcuts";
    /// <summary>
    /// Optional local directory path when the tab acts as a live folder portal.
    /// </summary>
    public string? FolderPortalPath { get; set; }
    public List<GridfinityItem> Items { get; set; } = [];
}

public sealed class GridfinityAppearance
{
    public bool OverrideGlobal { get; set; }
    public BackdropMaterial? Backdrop { get; set; }
    public double? Opacity { get; set; }
    public BackgroundStyleMode? BackgroundStyle { get; set; }
    public string? BackgroundColorHex { get; set; }
    public string? GradientSecondaryHex { get; set; }
    public string? AccentColorHex { get; set; }
    public IconSizeMode? IconSize { get; set; }
}

public sealed class GridfinityConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "New Gridfinity";
    public string MonitorDeviceName { get; set; } = string.Empty;
    public string MonitorEdidHash { get; set; } = string.Empty;
    public NormalizedRect NormalizedBounds { get; set; } = NormalizedRect.Default;
    public List<GridfinityTab> Tabs { get; set; } = [new GridfinityTab { Title = "General" }];
    public string? ActiveTabId { get; set; }
    public bool IsRolledUp { get; set; }
    public bool IsLocked { get; set; }
    /// <summary>
    /// Which edge displays the thicker resize grip rail and allows edge resizing for this Gridfinity.
    /// </summary>
    public ResizeEdge ActiveResizeEdge { get; set; } = ResizeEdge.Right;
    public GridfinityAppearance Appearance { get; set; } = new();
}
