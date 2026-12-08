namespace DesktopGridfinity.Core.Models;

/// <summary>
/// Position and size normalized to [0.0, 1.0] relative to a monitor's working area.
/// </summary>
public sealed record NormalizedRect(double X, double Y, double Width, double Height)
{
    public static NormalizedRect Default => new(0.03, 0.05, 0.24, 0.42);
}

/// <summary>
/// Device-independent rectangle in virtual desktop coordinates.
/// </summary>
public readonly record struct ScreenRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}

/// <summary>
/// Describes a connected monitor's working area and stable hardware identity.
/// </summary>
public sealed record MonitorDescriptor(
    string DeviceName,
    string EdidHash,
    ScreenRect WorkingArea,
    double DpiScale,
    bool IsPrimary);
