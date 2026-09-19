using Xunit;
using MdSave.Clipboard;
using MdSave.Core;
using MdSave.Hotkey;

namespace MdSave.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void RoundTrip_PersistsFolderAndHotkey()
    {
        var temp = Path.Combine(Path.GetTempPath(), "MdSaveSettings-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            SettingsStore.DirectoryOverride = temp;
            var settings = new AppSettings
            {
                SaveFolder = @"C:\notes",
                HotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT,
                HotkeyKey = 0x4D,
                SetupCompleted = true,
            };
            SettingsStore.Save(settings);

            var loaded = SettingsStore.Load();
            Assert.Equal(@"C:\notes", loaded.SaveFolder);
            Assert.True(loaded.SetupCompleted);
            Assert.Equal(NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, loaded.HotkeyModifiers);
            Assert.Equal(0x4Du, loaded.HotkeyKey);
        }
        finally
        {
            SettingsStore.DirectoryOverride = null;
            try { Directory.Delete(temp, recursive: true); } catch { }
        }
    }

    [Fact]
    public void Load_MissingOrCorrupt_ReturnsDefaults()
    {
        var temp = Path.Combine(Path.GetTempPath(), "MdSaveSettings-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            SettingsStore.DirectoryOverride = temp;
            Assert.False(Directory.Exists(Path.Combine(temp, "settings.json")));

            var defaults = SettingsStore.Load();
            Assert.Null(defaults.SaveFolder);
            Assert.False(defaults.SetupCompleted);
            Assert.Equal(HotkeyCombo.Default.Modifiers, defaults.HotkeyModifiers);
            Assert.Equal(HotkeyCombo.Default.VirtualKey, defaults.HotkeyKey);

            Directory.CreateDirectory(temp);
            File.WriteAllText(Path.Combine(temp, "settings.json"), "{ not json !!!");
            var afterCorrupt = SettingsStore.Load();
            Assert.NotNull(afterCorrupt);
        }
        finally
        {
            SettingsStore.DirectoryOverride = null;
            try { Directory.Delete(temp, recursive: true); } catch { }
        }
    }

    [Fact]
    public void FirstRunPrompted_IsIndependentFromSaveFolder()
    {
        // 初回案内をキャンセルした状態: 案内表示済み=true、保存先未設定。
        // この状態でも以後の起動で初回ダイアログを出さないこと（RC2修正）。
        var temp = Path.Combine(Path.GetTempPath(), "MdSaveSettings-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            SettingsStore.DirectoryOverride = temp;
            var settings = new AppSettings { FirstRunPrompted = true, SaveFolder = null, SetupCompleted = false };
            SettingsStore.Save(settings);

            var loaded = SettingsStore.Load();
            Assert.True(loaded.FirstRunPrompted);
            Assert.Null(loaded.SaveFolder);
            Assert.False(loaded.SetupCompleted);
        }
        finally
        {
            SettingsStore.DirectoryOverride = null;
            try { Directory.Delete(temp, recursive: true); } catch { }
        }
    }

    [Fact]
    public void FreshSettings_PromptInitialFolderAgain()
    {
        var temp = Path.Combine(Path.GetTempPath(), "MdSaveSettings-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            SettingsStore.DirectoryOverride = temp;
            var fresh = SettingsStore.Load();
            Assert.False(fresh.FirstRunPrompted);
            Assert.False(fresh.SetupCompleted);
        }
        finally
        {
            SettingsStore.DirectoryOverride = null;
            try { Directory.Delete(temp, recursive: true); } catch { }
        }
    }

    [Fact]
    public void HotkeyProperty_StripsNoRepeatFlag()
    {
        var s = new AppSettings { HotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_NOREPEAT, HotkeyKey = 0x4D };
        Assert.Equal(NativeMethods.MOD_CONTROL, s.Hotkey.Modifiers);
        Assert.True((s.Hotkey.RegistrationModifiers & NativeMethods.MOD_NOREPEAT) != 0);
    }
}

public class HotkeyComboTests
{
    [Fact]
    public void Default_IsCtrlM_AndHasRequiredModifier()
    {
        var d = HotkeyCombo.Default;
        Assert.Equal(NativeMethods.MOD_CONTROL, d.Modifiers);
        Assert.Equal(0x4Du, d.VirtualKey);
        Assert.True(d.HasRequiredModifier);
        Assert.Equal("Ctrl+M", d.Display);
    }

    [Fact]
    public void Fallback_IsCtrlAltM()
    {
        Assert.Equal("Ctrl+Alt+M", HotkeyCombo.Fallback.Display);
    }

    [Theory]
    [InlineData(0u, 0x41u, false)]              // bare letter → invalid
    [InlineData(NativeMethods.MOD_SHIFT, 0x41u, false)] // Shift only → invalid
    [InlineData(NativeMethods.MOD_CONTROL, 0x41u, true)]
    [InlineData(NativeMethods.MOD_WIN | NativeMethods.MOD_SHIFT, 0x4Au, true)]
    public void HasRequiredModifier_RequiresCtrlAltWin(uint mods, uint vk, bool expected)
    {
        Assert.Equal(expected, new HotkeyCombo(mods, vk).HasRequiredModifier);
    }

    [Fact]
    public void Display_FormatsKeys()
    {
        Assert.Equal("Ctrl+Shift+K", new HotkeyCombo(NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, 0x4B).Display);
        Assert.Equal("Alt+F5", new HotkeyCombo(NativeMethods.MOD_ALT, 0x74).Display);
    }
}
