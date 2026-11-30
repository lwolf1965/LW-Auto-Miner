namespace ClientPlugin.Settings;

/// <summary>
/// A key as text ("F3", "Ctrl+N"), from its Windows virtual-key code. The game's own key text uses key glyphs, which
/// can come out empty as plain text (found in LW Build Planner, where this is from). Pure.
/// </summary>
internal static class KeyNames
{
    public static string Describe(int vk, bool ctrl, bool alt, bool shift)
    {
        string key = vk switch
        {
            >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
            >= 0x60 and <= 0x69 => "Num" + (vk - 0x60),
            0xBB => "+", 0xBD => "-", 0x6B => "Num+", 0x6D => "Num-",
            0x2D => "Insert", 0x2E => "Delete", 0x24 => "Home", 0x23 => "End",
            0x21 => "PageUp", 0x22 => "PageDown", 0x20 => "Space", 0x0D => "Enter", 0x09 => "Tab", 0x13 => "Pause",
            _ => $"VK 0x{vk:X2}"
        };
        return (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + key;
    }
}
