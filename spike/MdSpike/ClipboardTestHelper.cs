using System.Runtime.InteropServices;
using System.Text;
using MdSave.Clipboard;

namespace MdSpike;

/// <summary>Clipboard fixtures/inspectors for the spike scenarios.</summary>
internal static class ClipboardTestHelper
{
    public static void SetText(string text)
    {
        SetRaw(NativeMethods.CF_UNICODETEXT, Encoding.Unicode.GetBytes(text + "\0"));
    }

    public static void SetRaw(uint format, byte[] data)
    {
        if (!TryOpenClipboard())
        {
            throw new InvalidOperationException("OpenClipboard failed");
        }
        try
        {
            NativeMethods.EmptyClipboard();
            IntPtr h = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)data.Length);
            IntPtr ptr = NativeMethods.GlobalLock(h);
            Marshal.Copy(data, 0, ptr, data.Length);
            NativeMethods.GlobalUnlock(h);
            if (NativeMethods.SetClipboardData(format, h) == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(h);
                throw new InvalidOperationException($"SetClipboardData({format}) failed");
            }
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static bool TryOpenClipboard()
    {
        for (int i = 0; i < 20; i++)
        {
            if (NativeMethods.OpenClipboard(IntPtr.Zero))
            {
                return true;
            }
            Thread.Sleep(25);
        }
        return false;
    }

    public static string? GetText()
    {
        if (!NativeMethods.OpenClipboard(IntPtr.Zero))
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
            IntPtr ptr = NativeMethods.GlobalLock(h);
            var s = Marshal.PtrToStringUni(ptr) ?? "";
            NativeMethods.GlobalUnlock(h);
            return s.TrimEnd('\0');
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    /// <summary>Minimal 32bpp DIB: BITMAPINFOHEADER + pixel rows (bottom-up).</summary>
    public static byte[] MakeDib(int width, int height)
    {
        int pixelBytes = width * height * 4;
        var dib = new byte[40 + pixelBytes];
        // BITMAPINFOHEADER
        WriteUInt32(dib, 0, 40);          // biSize
        WriteInt32(dib, 4, width);        // biWidth
        WriteInt32(dib, 8, height);       // biHeight (positive = bottom-up)
        WriteUInt16(dib, 12, 1);          // biPlanes
        WriteUInt16(dib, 14, 32);         // biBitCount
        WriteUInt32(dib, 16, 0);          // biCompression = BI_RGB
        WriteUInt32(dib, 20, (uint)pixelBytes);
        for (int i = 0; i < pixelBytes; i++)
        {
            dib[40 + i] = (byte)(i % 251);
        }
        return dib;
    }

    public static void SetHdrop(IReadOnlyList<string> files)
    {
        var data = BuildHdrop(files);
        SetRaw(NativeMethods.CF_HDROP, data);
    }

    public static byte[] BuildHdrop(IReadOnlyList<string> files)
    {
        // DROPFILES(20) + double-null-terminated UTF-16 path list.
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((uint)20);   // pFiles offset
        w.Write((int)0);     // pt.x
        w.Write((int)0);     // pt.y
        w.Write((uint)0);    // fNC
        w.Write((uint)1);    // fWide
        foreach (var f in files)
        {
            w.Write(Encoding.Unicode.GetBytes(f));
            w.Write((ushort)0);
        }
        w.Write((ushort)0);
        w.Flush();
        return ms.ToArray();
    }

    public static byte[]? ReadFormat(uint format)
    {
        if (!NativeMethods.OpenClipboard(IntPtr.Zero))
        {
            return null;
        }
        try
        {
            if (!NativeMethods.IsClipboardFormatAvailable(format))
            {
                return null;
            }
            IntPtr h = NativeMethods.GetClipboardData(format);
            nuint size = NativeMethods.GlobalSize(h);
            IntPtr ptr = NativeMethods.GlobalLock(h);
            var buf = new byte[(int)size];
            Marshal.Copy(ptr, buf, 0, buf.Length);
            NativeMethods.GlobalUnlock(h);
            return buf;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    public static IReadOnlyList<string> ParseHdrop(byte[] data)
    {
        int pFiles = BitConverter.ToInt32(data, 0);
        var paths = new List<string>();
        var sb = new StringBuilder();
        int i = pFiles;
        while (i + 1 < data.Length)
        {
            ushort ch = (ushort)(data[i] | (data[i + 1] << 8));
            i += 2;
            if (ch == 0)
            {
                if (sb.Length == 0)
                {
                    break; // terminating double-null
                }
                paths.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append((char)ch);
            }
        }
        return paths;
    }

    private static void WriteUInt32(byte[] b, int off, uint v) => BitConverter.GetBytes(v).CopyTo(b, off);
    private static void WriteInt32(byte[] b, int off, int v) => BitConverter.GetBytes(v).CopyTo(b, off);
    private static void WriteUInt16(byte[] b, int off, ushort v) => BitConverter.GetBytes(v).CopyTo(b, off);
}
