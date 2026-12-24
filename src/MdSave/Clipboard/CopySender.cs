using System.Diagnostics;

namespace MdSave.Clipboard;

/// <summary>Sends the synthetic copy keystroke to the current foreground window.</summary>
internal static class CopySender
{
    private const ushort VkC = 0x43; // 'C'
    public const ushort VkControl = 0x11;
    public const ushort VkShift = 0x10;
    public const ushort VkMenu = 0x12;
    public const ushort VkLWin = 0x5B;
    public const ushort VkRWin = 0x5C;

    /// <summary>
    /// Builds the physical-release wait list for a hotkey: the combo's own
    /// modifiers, plus Shift unconditionally. Even when the registered combo
    /// has no Shift (e.g. Ctrl+M), sending Ctrl+C while the user still holds
    /// Shift would deliver Ctrl+Shift+C to the target app.
    /// </summary>
    public static IReadOnlyList<ushort> BuildReleaseWaitKeys(uint modifiers, ushort hotkeyVk)
    {
        var keys = new List<ushort> { VkShift };
        if ((modifiers & NativeMethods.MOD_CONTROL) != 0) keys.Add(VkControl);
        if ((modifiers & NativeMethods.MOD_ALT) != 0) keys.Add(VkMenu);
        if ((modifiers & NativeMethods.MOD_WIN) != 0) { keys.Add(VkLWin); keys.Add(VkRWin); }
        keys.Add(hotkeyVk);
        return keys.Distinct().ToList();
    }

    /// <summary>Waits until the hotkey keys are physically released (bounded).</summary>
    public static void WaitForPhysicalRelease(IEnumerable<ushort> virtualKeys, TimeSpan maxWait)
    {
        var keys = virtualKeys.ToArray();
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < maxWait && AnyKeyDown(keys))
        {
            Thread.Sleep(10);
        }
    }

    public static bool AnyKeyDown(params ushort[] virtualKeys)
    {
        foreach (ushort vk in virtualKeys)
        {
            if ((NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Sends Ctrl+C via SendInput. Throws on hard failure (rare).</summary>
    public static void SendCtrlC()
    {
        ushort scan = (ushort)NativeMethods.MapVirtualKey(VkC, NativeMethods.MAPVK_VK_TO_VSC);
        ushort scanCtrl = (ushort)NativeMethods.MapVirtualKey(VkControl, NativeMethods.MAPVK_VK_TO_VSC);

        var inputs = new NativeMethods.INPUT[4];
        inputs[0] = Key(VkControl, scanCtrl, down: true);
        inputs[1] = Key(VkC, scan, down: true);
        inputs[2] = Key(VkC, scan, down: false);
        inputs[3] = Key(VkControl, scanCtrl, down: false);

        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());
        LastSent = sent;
        LastWin32Error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        if (sent != inputs.Length)
        {
            throw new InvalidOperationException($"SendInput sent {sent}/{inputs.Length} (win32err={LastWin32Error}, sizeof(INPUT)={System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>()})");
        }
    }

    private const ushort VkTab = 0x09;

    /// <summary>
    /// Sends a quick Alt+Tab: switches the foreground to the most recently
    /// used window. Used by the on-demand mode when the shell (taskbar)
    /// holds the foreground after a shortcut-key launch.
    /// </summary>
    public static void SendAltTab()
    {
        ushort scanTab = (ushort)NativeMethods.MapVirtualKey(VkTab, NativeMethods.MAPVK_VK_TO_VSC);
        ushort scanAlt = (ushort)NativeMethods.MapVirtualKey(VkMenu, NativeMethods.MAPVK_VK_TO_VSC);

        var inputs = new NativeMethods.INPUT[4];
        inputs[0] = Key(VkMenu, scanAlt, down: true);
        inputs[1] = Key(VkTab, scanTab, down: true);
        inputs[2] = Key(VkTab, scanTab, down: false);
        inputs[3] = Key(VkMenu, scanAlt, down: false);

        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());
        LastSent = sent;
        LastWin32Error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        if (sent != inputs.Length)
        {
            throw new InvalidOperationException($"SendInput (Alt+Tab) sent {sent}/{inputs.Length} (win32err={LastWin32Error})");
        }
    }

    public static uint LastSent { get; private set; }
    public static int LastWin32Error { get; private set; }

    private static NativeMethods.INPUT Key(ushort vk, ushort scan, bool down)
    {
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.INPUTUNION
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scan,
                    dwFlags = down ? 0u : NativeMethods.KEYEVENTF_KEYUP,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero,
                },
            },
        };
    }
}
