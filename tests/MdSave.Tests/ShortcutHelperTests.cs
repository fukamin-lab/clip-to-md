using MdSave.Clipboard;
using MdSave.Core;
using MdSave.Hotkey;
using Xunit;

namespace MdSave.Tests;

public sealed class ShortcutHelperTests
{
    [Fact]
    public void CtrlM_IsExpressible()
    {
        var combo = new HotkeyCombo(NativeMethods.MOD_CONTROL, 0x4D);
        Assert.Equal("Ctrl+M", ShortcutHelper.HotkeyString(combo));
    }

    [Fact]
    public void CtrlAltM_IsExpressible()
    {
        var combo = new HotkeyCombo(NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, 0x4D);
        Assert.Equal("Ctrl+Alt+M", ShortcutHelper.HotkeyString(combo));
    }

    [Fact]
    public void WinKey_IsNotExpressible()
    {
        var combo = new HotkeyCombo(NativeMethods.MOD_CONTROL | NativeMethods.MOD_WIN, 0x4D);
        Assert.Null(ShortcutHelper.HotkeyString(combo));
    }

    [Fact]
    public void ResidentMode_DefaultsToOff()
    {
        var settings = new AppSettings();
        Assert.False(settings.ResidentMode);
    }
}
