using System.Text.Json.Serialization;

namespace DesktopGridfinity.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppThemeMode
{
    System,
    Dark,
    Light
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BackdropMaterial
{
    Mica,
    Acrylic,
    Tabbed,
    ClearGlass
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IconSizeMode
{
    Small,
    Medium,
    Large,
    CompactList
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BackgroundStyleMode
{
    TintedGlass,
    Solid,
    SubtleGradient
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ResizeEdge
{
    Right,
    Left,
    Bottom,
    Top,
    All
}

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8
}
