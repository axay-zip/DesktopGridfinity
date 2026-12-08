namespace DesktopGridfinity.Core.Models;

public sealed class GlobalHotkeyConfig
{
    public bool Enabled { get; set; } = true;
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.Control | HotkeyModifiers.Alt;
    /// <summary>
    /// Win32 Virtual-Key code (default 0x48 = 'H').
    /// </summary>
    public int VirtualKey { get; set; } = 0x48;
    public string DisplayText { get; set; } = "Ctrl + Alt + H";
}

public sealed class QuickHideButtonConfig
{
    public bool IsVisible { get; set; } = true;
    /// <summary>
    /// Keeps the persistent Quick-Hide pill accessible above open windows.
    /// </summary>
    public bool StayOnTop { get; set; } = true;
    public double Opacity { get; set; } = 0.88;
    public string MonitorDeviceName { get; set; } = string.Empty;
    public double NormalizedX { get; set; } = 0.91;
    public double NormalizedY { get; set; } = 0.03;
}

public sealed class GridfinityLayoutSnapshot
{
    public string GridfinityId { get; set; } = string.Empty;
    public string MonitorDeviceName { get; set; } = string.Empty;
    public string MonitorEdidHash { get; set; } = string.Empty;
    public NormalizedRect NormalizedBounds { get; set; } = NormalizedRect.Default;
}

public sealed class AppConfig
{
    public int SchemaVersion { get; set; } = 2;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public bool SyncWindowsAccent { get; set; } = true;
    public string CustomAccentHex { get; set; } = "#0078D4";

    public BackdropMaterial GlobalBackdrop { get; set; } = BackdropMaterial.Acrylic;
    public double GlobalOpacity { get; set; } = 0.78;
    public BackgroundStyleMode GlobalBackgroundStyle { get; set; } = BackgroundStyleMode.TintedGlass;
    public string GlobalBackgroundColorHex { get; set; } = "#1C212B";
    public string GlobalGradientSecondaryHex { get; set; } = "#11161F";
    public IconSizeMode GlobalIconSize { get; set; } = IconSizeMode.Medium;

    public bool StartWithWindows { get; set; }
    public bool DoubleClickDesktopToHide { get; set; } = true;
    public bool AreGridfinitiesHidden { get; set; }
    public bool LockAllGridfinities { get; set; }
    public bool SnapToEdges { get; set; } = true;
    public bool SnapToNeighbors { get; set; } = true;
    public double SnapDistanceDip { get; set; } = 12.0;

    public GlobalHotkeyConfig QuickHideHotkey { get; set; } = new();
    public QuickHideButtonConfig QuickHideButton { get; set; } = new();

    public List<GridfinityConfig> Gridfinities { get; set; } = [];
    public Dictionary<string, List<GridfinityLayoutSnapshot>> MonitorProfiles { get; set; } = new();
}
