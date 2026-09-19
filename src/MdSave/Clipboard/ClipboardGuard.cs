using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MdSave.Clipboard;

/// <summary>
/// Captures and restores clipboard contents around the synthetic copy.
/// Mandatory guarantee: plain text (CF_UNICODETEXT) is restored exactly.
/// Other whitelisted formats are best-effort (see WORKLOG / README).
/// All methods must be called on the STA UI thread.
/// </summary>
internal static class ClipboardGuard
{
    private const int OpenRetryDelayMs = 25;
    private const int OpenRetryMax = 12; // ~300ms worst case

    private static NativeWindow? _ownerWindow;

    /// <summary>
    /// Hidden window used as the clipboard owner. Opening with a real HWND
    /// keeps EmptyClipboard/SetClipboardData ownership semantics intact
    /// (OpenClipboard(NULL) is documented to break them). UI thread only.
    /// </summary>
    private static IntPtr OwnerWindow
    {
        get
        {
            if (_ownerWindow == null || _ownerWindow.Handle == IntPtr.Zero)
            {
                _ownerWindow = new NativeWindow();
                _ownerWindow.CreateHandle(new CreateParams { Caption = "MdSave clipboard owner" });
            }
            return _ownerWindow.Handle;
        }
    }

    public static ClipboardSnapshot? TryCapture()
    {
        if (!TryOpenClipboard(out _))
        {
            return null;
        }

        try
        {
            return CaptureSnapshot(
                NativeMethods.IsClipboardFormatAvailable(NativeMethods.CF_UNICODETEXT), CaptureFormat);
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }

    }

    // This part can be tested with synthetic formats without touching the
    // user's desktop clipboard. The caller holds the clipboard open.
    internal static ClipboardSnapshot? CaptureSnapshot(bool requiresText,
        Action<ClipboardSnapshot, uint> captureFormat)
    {
        var snap = new ClipboardSnapshot();
        foreach (uint fmt in ClipboardFormats.Preserved)
        {
            try { captureFormat(snap, fmt); }
            catch { /* Optional formats are best effort; required text is checked below. */ }
        }
        // Do not send Ctrl+C if oversized/unreadable original text was not
        // preserved. Restoring a partial snapshot could otherwise lose it.
        if (requiresText && !snap.Entries.Any(e => e.Format == NativeMethods.CF_UNICODETEXT))
            return null;
        snap.OriginalText = DecodeText(snap);
        return snap;
    }

    public static string? ReadText()
    {
        if (!TryOpenClipboard(out _))
        {
            return null;
        }
        try
        {
            if (!NativeMethods.IsClipboardFormatAvailable(NativeMethods.CF_UNICODETEXT))
            {
                return null;
            }
            IntPtr h = NativeMethods.GetClipboardData(NativeMethods.CF_UNICODETEXT);
            return h == IntPtr.Zero ? null : ReadUnicode(h);
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    /// <summary>
    /// Restores the snapshot. Returns true only when every captured entry
    /// (including the mandatory CF_UNICODETEXT) was placed back successfully.
    /// A snapshot without any text entry counts as restored when its binary
    /// entries were set.
    /// </summary>
    public static bool Restore(ClipboardSnapshot snapshot)
    {
        if (!TryOpenClipboard(out _))
        {
            return false;
        }

        try
        {
            if (!NativeMethods.EmptyClipboard()) return false;

            // Plain text first so Windows can synthesize CF_TEXT etc.
            bool allSet = true;
            foreach (var entry in Ordered(snapshot))
            {
                if (!SetEntry(entry))
                {
                    allSet = false;
                }
            }
            return allSet;
        }
        catch
        {
            return false;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static IEnumerable<ClipboardEntry> Ordered(ClipboardSnapshot snapshot)
    {
        return snapshot.Entries.OrderByDescending(e => e.Format == NativeMethods.CF_UNICODETEXT)
                               .ThenByDescending(e => e.Format == NativeMethods.CF_TEXT)
                               .ThenBy(e => e.Format);
    }

    private static bool SetEntry(ClipboardEntry entry)
    {
        IntPtr h = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)entry.Data.Length);
        if (h == IntPtr.Zero)
        {
            return false;
        }

        IntPtr ptr = NativeMethods.GlobalLock(h);
        if (ptr == IntPtr.Zero)
        {
            NativeMethods.GlobalFree(h);
            return false;
        }
        try
        {
            Marshal.Copy(entry.Data, 0, ptr, entry.Data.Length);
        }
        finally
        {
            NativeMethods.GlobalUnlock(h);
        }

        if (NativeMethods.SetClipboardData(entry.Format, h) == IntPtr.Zero)
        {
            NativeMethods.GlobalFree(h);
            return false;
        }
        // On success the system owns the handle; do not free it.
        return true;
    }

    private static void CaptureFormat(ClipboardSnapshot snap, uint fmt)
    {
        if (!NativeMethods.IsClipboardFormatAvailable(fmt))
        {
            return;
        }

        IntPtr h = NativeMethods.GetClipboardData(fmt);
        if (h == IntPtr.Zero)
        {
            return;
        }

        nuint size = NativeMethods.GlobalSize(h);
        if (size == 0 || size > (nuint)ClipboardFormats.MaxPreservedBytes)
        {
            return;
        }

        IntPtr ptr = NativeMethods.GlobalLock(h);
        if (ptr == IntPtr.Zero)
        {
            return;
        }
        try
        {
            var buf = new byte[(int)size];
            Marshal.Copy(ptr, buf, 0, buf.Length);
            snap.Entries.Add(new ClipboardEntry { Format = fmt, Data = buf });
        }
        finally
        {
            NativeMethods.GlobalUnlock(h);
        }
    }

    private static string? DecodeText(ClipboardSnapshot snap)
    {
        var entry = snap.Entries.FirstOrDefault(e => e.Format == NativeMethods.CF_UNICODETEXT);
        return entry == null ? null : DecodeUtf16(entry.Data);
    }

    private static string ReadUnicode(IntPtr h)
    {
        IntPtr ptr = NativeMethods.GlobalLock(h);
        if (ptr == IntPtr.Zero)
        {
            return string.Empty;
        }
        try
        {
            nuint bytes = NativeMethods.GlobalSize(h);
            if (bytes == 0)
            {
                return string.Empty;
            }
            var buf = new byte[(int)bytes];
            Marshal.Copy(ptr, buf, 0, buf.Length);
            return DecodeUtf16(buf);
        }
        finally
        {
            NativeMethods.GlobalUnlock(h);
        }
    }

    /// <summary>
    /// Decodes UTF-16 clipboard data. GlobalSize can exceed the logical string
    /// (allocation rounding); truncate at the first NUL to avoid junk.
    /// </summary>
    private static string DecodeUtf16(byte[] data)
    {
        var s = Encoding.Unicode.GetString(data);
        int nul = s.IndexOf('\0');
        return nul >= 0 ? s[..nul] : s;
    }

    internal static bool TryOpenClipboard(out int attempts)
    {
        attempts = 0;
        while (attempts < OpenRetryMax)
        {
            attempts++;
            if (NativeMethods.OpenClipboard(OwnerWindow))
            {
                return true;
            }
            Thread.Sleep(OpenRetryDelayMs);
        }
        return false;
    }
}
