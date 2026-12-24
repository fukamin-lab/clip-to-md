using MdSave.Clipboard;
using MdSave.Hotkey;

namespace MdSave.Core;

/// <summary>
/// Manages the Start Menu shortcuts used by the on-demand (non-resident)
/// mode: "ClipToMd" launches a single capture (and carries the shortcut
/// key), "ClipToMd Settings" opens the settings form. Shortcut keys are the
/// Windows .lnk mechanism, so no process has to stay resident to listen
/// for the key. Uses WScript.Shell through COM (dynamic), which is the
/// same mechanism the setup scripts use.
/// </summary>
public static class ShortcutHelper
{
    public static string CaptureShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        "Programs", "ClipToMd.lnk");

    public static string SettingsShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        "Programs", "ClipToMd Settings.lnk");

    /// <summary>
    /// The WScript.Shell hotkey string for a combo (e.g. "Ctrl+M"), or null
    /// when the combo cannot be expressed as a shortcut key: the Win key
    /// is not supported for .lnk hotkeys.
    /// </summary>
    internal static string? HotkeyString(HotkeyCombo combo)
    {
        if ((combo.Modifiers & NativeMethods.MOD_WIN) != 0)
        {
            return null;
        }
        return combo.Display;
    }

    /// <summary>
    /// Creates or updates the capture shortcut with the combo as its
    /// shortcut key. Returns false when the combo is not expressible or
    /// the shortcut could not be written.
    /// </summary>
    public static bool ApplyHotkey(HotkeyCombo combo)
    {
        var hotkey = HotkeyString(combo);
        if (hotkey == null)
        {
            return false;
        }
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
            {
                return false;
            }
            WriteShortcut(CaptureShortcutPath, exe, "--capture", hotkey, "ClipToMd");
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Removes the shortcut key (the shortcut itself stays, recreated
    /// without a key). The file is deleted and rewritten rather than edited
    /// in place: Explorer keeps a shell hotkey registration alive when the
    /// .lnk is merely edited, and only releases it once the file is gone.
    /// </summary>
    public static void ClearHotkey()
    {
        try
        {
            if (!File.Exists(CaptureShortcutPath))
            {
                return;
            }
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
            {
                return;
            }
            WriteShortcut(CaptureShortcutPath, exe, "", "", "ClipToMd");
        }
        catch
        {
            // Best effort; a stale key is corrected on the next apply.
        }
    }

    /// <summary>Creates or updates the settings shortcut (no key).</summary>
    public static void EnsureSettingsShortcut()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
            {
                return;
            }
            WriteShortcut(SettingsShortcutPath, exe, "", "", "ClipToMd Settings");
        }
        catch
        {
            // Best effort; the settings form is also reachable by
            // launching the executable directly.
        }
    }

    private static dynamic CreateShell()
    {
        var type = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell is unavailable");
        return Activator.CreateInstance(type)!;
    }

    private static void WriteShortcut(string path, string target, string arguments, string hotkey, string description)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        // Always write a fresh file: editing an existing .lnk in place
        // leaves Explorer's registration for the previous shortcut key
        // alive, so a removed or changed key would keep firing.
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        var shell = CreateShell();
        var link = shell.CreateShortcut(path);
        link.TargetPath = target;
        link.Arguments = arguments;
        link.WorkingDirectory = Path.GetDirectoryName(target) ?? "";
        link.IconLocation = target + ",0";
        link.Description = description;
        link.Hotkey = hotkey;
        link.Save();
    }
}
