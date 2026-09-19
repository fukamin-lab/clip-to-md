using MdSave.Clipboard;

namespace MdSave.Hotkey;

/// <summary>A global hotkey combination (modifiers without MOD_NOREPEAT; added at registration time).</summary>
public readonly record struct HotkeyCombo(uint Modifiers, uint VirtualKey)
{
    public static HotkeyCombo Default => new(NativeMethods.MOD_CONTROL, 0x4D); // Ctrl+M
    public static HotkeyCombo Fallback => new(NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, 0x4D); // Ctrl+Alt+M

    public uint RegistrationModifiers => Modifiers | NativeMethods.MOD_NOREPEAT;

    public bool HasRequiredModifier =>
        (Modifiers & (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_WIN)) != 0;

    public string Display
    {
        get
        {
            var parts = new List<string>();
            if ((Modifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((Modifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((Modifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((Modifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
            parts.Add(VirtualKeyToName(VirtualKey));
            return string.Join("+", parts);
        }
    }

    private static string VirtualKeyToName(uint vk) => vk switch
    {
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),           // 0-9
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),           // A-Z
        >= 0x70 and <= 0x7B => $"F{vk - 0x70 + 1}",             // F1-F12
        0x20 => "Space",
        0x2D => "Insert",
        0x2E => "Delete",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x24 => "Home",
        0x23 => "End",
        0x26 => "Up",
        0x28 => "Down",
        0x25 => "Left",
        0x27 => "Right",
        0xBC => ",",
        0xBE => ".",
        0xBF => "/",
        0xBB => ";",
        0xBD => "-",
        0xDB => "[",
        0xDD => "]",
        0xDC => "\\",
        0xDE => "'",
        0xC0 => "`",
        0xDF => "F13",
        _ => $"VK_{vk:X2}",
    };
}
