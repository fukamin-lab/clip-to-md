using System.Text;

namespace MdSave.Core;

public sealed record SaveOutcome(bool Success, string? Error = null, string? SavedPath = null, bool Conflict = false);

/// <summary>
/// File writing with race-safe semantics:
/// - New / keep-both: exclusive creation (FileMode.CreateNew).
/// - Replace: temp file + File.Replace so a mid-write failure never
///   destroys or truncates the existing file.
/// </summary>
public static class SaveService
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public const string TempSuffix = ".~mdsave.tmp";

    public static byte[] Encode(string text) => Utf8NoBom.GetBytes(text);

    /// <summary>Exclusive create. Conflict=true when the file already exists.</summary>
    public static SaveOutcome SaveNew(string directory, string fileName, string text)
        => SaveNew(directory, fileName, text, new VolumeFileNameLimitProvider());

    internal static SaveOutcome SaveNew(string directory, string fileName, string text,
        IFileNameLimitProvider limitProvider)
    {
        bool created = false;
        try
        {
            var validationError = NameNormalizer.Validate(fileName,
                limitProvider.GetMaximumComponentLength(directory));
            if (validationError != null)
            {
                return new SaveOutcome(false, Error: validationError);
            }

            var path = Path.Combine(directory, fileName);
            using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            var bytes = Encode(text);
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(flushToDisk: false);
            return new SaveOutcome(true, SavedPath: path);
        }
        catch (IOException) when (!created && File.Exists(Path.Combine(directory, fileName)))
        {
            // Exclusive create lost a race (file appeared between check and create).
            return new SaveOutcome(false, Conflict: true);
        }
        catch (Exception ex)
        {
            // Even for non-I/O failures, only clean up a file created by this call.
            if (created)
            {
                TryDelete(Path.Combine(directory, fileName));
            }
            return new SaveOutcome(false, Error: DescribeError(ex));
        }
    }

    /// <summary>
    /// Overwrites via a temporary file in the same directory followed by
    /// File.Replace. The existing file is never left empty/corrupt on failure.
    /// </summary>
    public static SaveOutcome ReplaceExisting(string path, string text)
    {
        string? tmp = null;
        bool created = false;
        try
        {
            // A separate short name also works when the target already has the
            // volume's maximum component length. Never truncate another file.
            tmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,
                Guid.NewGuid().ToString("N") + TempSuffix);
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                var bytes = Encode(text);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            // If atomic replacement is unavailable, fail while preserving the
            // destination. An overwrite-copy fallback can truncate user data.
            File.Replace(tmp, path, destinationBackupFileName: null);
            return new SaveOutcome(true, SavedPath: path);
        }
        catch (Exception ex)
        {
            if (created && tmp != null) TryDelete(tmp);
            return new SaveOutcome(false, Error: DescribeError(ex));
        }
    }

    /// <summary>Returns the first unused "name (n).md" starting at n=2.</summary>
    public static string ResolveKeepBothName(string directory, string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        for (int n = 2; ; n++)
        {
            var candidate = $"{stem} ({n}){Path.GetExtension(fileName)}";
            var candidatePath = Path.Combine(directory, candidate);
            if (!File.Exists(candidatePath) && !Directory.Exists(candidatePath))
            {
                return candidate;
            }
        }
    }

    public static bool DirectoryUsable(string? directory)
        => !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory);

    public static string DescribeError(Exception ex) => ex switch
    {
        PathTooLongException => "保存先を含むパスが長すぎます。保存先またはファイル名を短くしてください。",
        UnauthorizedAccessException => "保存先への書き込み権限がありません",
        DirectoryNotFoundException => "保存先フォルダが存在しません",
        FileNotFoundException => "ファイルが見つかりません",
        IOException io when IsDiskFull(io) => "ディスク容量が不足しています",
        IOException => "ファイルを書き込めません（使用中の可能性）",
        NotSupportedException => "この保存先には書き込めません",
        _ => "保存に失敗しました",
    };

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* best effort */ }
    }

    private static bool IsDiskFull(IOException ex) =>
        ex.HResult == unchecked((int)0x80070070); // ERROR_DISK_FULL
}
