using Microsoft.Win32;

namespace MdSave.Core;

/// <summary>Per-user autostart via HKCU Run (no admin required).</summary>
public static class AutoStartManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "ClipToMd";
    private const string LegacyValueName = "MdSave";

    /// <summary>(Re)writes the Run entry to the current executable path.</summary>
    public static bool EnsureRegistered()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key == null)
            {
                return false;
            }
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"", RegistryValueKind.String);
            // Remove the pre-rename entry so only ClipToMd remains.
            key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void Remove()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
            key?.DeleteValue(LegacyValueName, throwOnMissingValue: false);
        }
        catch
        {
            // Best effort during uninstall/exit.
        }
    }
}
