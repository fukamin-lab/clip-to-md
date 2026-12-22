using System.Text.Json;
using System.Text.Json.Serialization;
using MdSave.Clipboard;
using MdSave.Hotkey;

namespace MdSave.Core;

public sealed class AppSettings
{
    public string? SaveFolder { get; set; }
    public uint HotkeyModifiers { get; set; } = NativeMethods.MOD_CONTROL;
    public uint HotkeyKey { get; set; } = 0x4D; // 'M'
    /// <summary>保存先が設定済み（初回選択で確定済み）。</summary>
    public bool SetupCompleted { get; set; }
    /// <summary>true なら常駐モード（トレイ常駐＋ログイン時自動起動）。
    /// false（既定）は都度起動で、ショートカットキーから起動して
    /// 1回取り込んで終了する。</summary>
    public bool ResidentMode { get; set; }
    /// <summary>初回のフォルダ選択案内を一度表示した（キャンセル含む）。
    /// SetupCompleted とは独立の状態。true なら以後の起動で再表示しない。</summary>
    public bool FirstRunPrompted { get; set; }

    [JsonIgnore]
    public HotkeyCombo Hotkey => new(HotkeyModifiers & ~NativeMethods.MOD_NOREPEAT, HotkeyKey);
}

public static class SettingsStore
{
    /// <summary>Test hook: redirects storage to a temp directory when set.</summary>
    internal static string? DirectoryOverride;

    private static string DirectoryPath =>
        DirectoryOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipToMd");

    private static string LegacyDirectoryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MdSave");

    private static bool _migrationDone;

    /// <summary>One-time migration after the rename to ClipToMd: when the
    /// ClipToMd settings file does not exist yet but the legacy MdSave one
    /// does, copy it over so the save folder and hotkey survive.</summary>
    private static void EnsureMigrated()
    {
        if (_migrationDone || DirectoryOverride != null)
        {
            return;
        }
        _migrationDone = true;
        try
        {
            var legacy = Path.Combine(LegacyDirectoryPath, "settings.json");
            if (!File.Exists(FilePath) && File.Exists(legacy))
            {
                Directory.CreateDirectory(DirectoryPath);
                File.Copy(legacy, FilePath);
            }
        }
        catch
        {
            // Migration failure is non-fatal; defaults apply.
        }
    }

    private static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        IncludeFields = false,
    };

    public static AppSettings Load()
    {
        EnsureMigrated();
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
                if (settings != null)
                {
                    return settings;
                }
            }
        }
        catch
        {
            // Corrupt settings fall back to defaults rather than crashing.
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        EnsureMigrated();
        try
        {
            System.IO.Directory.CreateDirectory(DirectoryPath);
            var json = JsonSerializer.Serialize(settings, Options);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch
        {
            // Persistence failure is non-fatal; the tool keeps working in-memory.
        }
    }
}
