namespace MdSave.Clipboard;

/// <summary>Preserved clipboard formats (best-effort, whitelist based).</summary>
internal static class ClipboardFormats
{
    /// <summary>
    /// Upper bound per preserved format. Larger or delay-rendered exotic
    /// formats are intentionally not materialized (documented constraint).
    /// </summary>
    public const int MaxPreservedBytes = 16 * 1024 * 1024;

    public static readonly uint HtmlFormat = NativeMethods.RegisterClipboardFormat("HTML Format");
    public static readonly uint RtfFormat = NativeMethods.RegisterClipboardFormat("Rich Text Format");

    public static readonly IReadOnlyList<uint> Preserved = Build();

    private static IReadOnlyList<uint> Build()
    {
        var list = new List<uint>
        {
            NativeMethods.CF_UNICODETEXT,
            NativeMethods.CF_DIB,
            NativeMethods.CF_DIBV5,
            NativeMethods.CF_HDROP,
            NativeMethods.CF_LOCALE,
        };
        if (HtmlFormat != 0) list.Add(HtmlFormat);
        if (RtfFormat != 0) list.Add(RtfFormat);
        return list;
    }
}

internal sealed class ClipboardEntry
{
    public uint Format { get; init; }
    public required byte[] Data { get; init; }
}

/// <summary>
/// Snapshot of the original clipboard taken before the synthetic Ctrl+C.
/// OriginalText is kept independently and is the source for the "Paste"
/// button (never read back from the post-copy clipboard).
/// </summary>
public sealed class ClipboardSnapshot
{
    public string? OriginalText { get; internal set; }
    internal List<ClipboardEntry> Entries { get; } = new();
}
