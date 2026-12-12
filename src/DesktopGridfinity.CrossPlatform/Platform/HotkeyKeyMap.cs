using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform;

/// <summary>Translates the config's Windows virtual-key hotkey into macOS (Carbon) and X11 terms.</summary>
public static class HotkeyKeyMap
{
    // kVK_ANSI_* for A–Z and 0–9 (Carbon HIToolbox/Events.h).
    private static readonly Dictionary<char, ushort> MacAnsi = new()
    {
        ['A'] = 0x00, ['S'] = 0x01, ['D'] = 0x02, ['F'] = 0x03, ['H'] = 0x04, ['G'] = 0x05, ['Z'] = 0x06, ['X'] = 0x07,
        ['C'] = 0x08, ['V'] = 0x09, ['B'] = 0x0B, ['Q'] = 0x0C, ['W'] = 0x0D, ['E'] = 0x0E, ['R'] = 0x0F, ['Y'] = 0x10,
        ['T'] = 0x11, ['1'] = 0x12, ['2'] = 0x13, ['3'] = 0x14, ['4'] = 0x15, ['6'] = 0x16, ['5'] = 0x17, ['9'] = 0x19,
        ['7'] = 0x1A, ['8'] = 0x1C, ['0'] = 0x1D, ['O'] = 0x1F, ['U'] = 0x20, ['I'] = 0x22, ['P'] = 0x23, ['L'] = 0x25,
        ['J'] = 0x26, ['K'] = 0x28, ['N'] = 0x2D, ['M'] = 0x2E
    };

    // kVK_F1 … kVK_F20.
    private static readonly ushort[] MacFunctionKeys =
    [
        0x7A, 0x78, 0x63, 0x76, 0x60, 0x61, 0x62, 0x64, 0x65, 0x6D,
        0x67, 0x6F, 0x69, 0x6B, 0x71, 0x6A, 0x40, 0x4F, 0x50, 0x5A
    ];

    private const int VkF1 = 0x70;

    public static ushort? ToMacKeyCode(int virtualKey)
    {
        if (virtualKey is >= 'A' and <= 'Z' or >= '0' and <= '9')
            return MacAnsi[(char)virtualKey];
        var f = virtualKey - VkF1;
        return f >= 0 && f < MacFunctionKeys.Length ? MacFunctionKeys[f] : null;
    }

    public static uint ToMacModifiers(HotkeyModifiers m)
    {
        uint result = 0;
        if (m.HasFlag(HotkeyModifiers.Control)) result |= 0x1000; // controlKey
        if (m.HasFlag(HotkeyModifiers.Alt)) result |= 0x0800;     // optionKey
        if (m.HasFlag(HotkeyModifiers.Shift)) result |= 0x0200;   // shiftKey
        if (m.HasFlag(HotkeyModifiers.Win)) result |= 0x0100;     // cmdKey
        return result;
    }

    public static ulong? ToX11Keysym(int virtualKey)
    {
        if (virtualKey is >= 'A' and <= 'Z')
            return (ulong)(virtualKey + 0x20); // XK_a … XK_z
        if (virtualKey is >= '0' and <= '9')
            return (ulong)virtualKey;           // XK_0 … XK_9
        var f = virtualKey - VkF1;
        return f is >= 0 and < 24 ? 0xFFBEul + (ulong)f : null; // XK_F1 … XK_F24
    }

    public static uint ToX11Modifiers(HotkeyModifiers m)
    {
        uint result = 0;
        if (m.HasFlag(HotkeyModifiers.Shift)) result |= 1;    // ShiftMask
        if (m.HasFlag(HotkeyModifiers.Control)) result |= 4;  // ControlMask
        if (m.HasFlag(HotkeyModifiers.Alt)) result |= 8;      // Mod1Mask
        if (m.HasFlag(HotkeyModifiers.Win)) result |= 64;     // Mod4Mask
        return result;
    }

    public static string FormatDisplay(GlobalHotkeyConfig cfg, HostOs os)
    {
        ArgumentNullException.ThrowIfNull(cfg);
        var key = KeyName(cfg.VirtualKey);

        if (os == HostOs.MacOS)
        {
            var symbols = "";
            if (cfg.Modifiers.HasFlag(HotkeyModifiers.Control)) symbols += "⌃";
            if (cfg.Modifiers.HasFlag(HotkeyModifiers.Alt)) symbols += "⌥";
            if (cfg.Modifiers.HasFlag(HotkeyModifiers.Shift)) symbols += "⇧";
            if (cfg.Modifiers.HasFlag(HotkeyModifiers.Win)) symbols += "⌘";
            return symbols + key;
        }

        var parts = new List<string>();
        if (cfg.Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (cfg.Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (cfg.Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (cfg.Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add(os == HostOs.Linux ? "Super" : "Win");
        parts.Add(key);
        return string.Join(" + ", parts);
    }

    private static string KeyName(int vk)
    {
        if (vk is >= 'A' and <= 'Z' or >= '0' and <= '9')
            return ((char)vk).ToString();
        var f = vk - VkF1;
        return f is >= 0 and < 24 ? $"F{f + 1}" : $"0x{vk:X2}";
    }
}
