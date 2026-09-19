using System.Text;
using MdSave.Clipboard;
using Xunit;

namespace MdSave.Tests;

public class ClipboardPreservationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RequiredTextNotCaptured_RefusesCapture(bool throws)
    {
        var snapshot = ClipboardGuard.CaptureSnapshot(true, (snap, format) =>
        {
            if (format == NativeMethods.CF_UNICODETEXT)
            {
                if (throws) throw new IOException("Synthetic unreadable format");
                return; // Oversized/invalid handle skipped by the native reader.
            }
            snap.Entries.Add(new ClipboardEntry { Format = format, Data = [1, 2] });
        });
        Assert.Null(snapshot); // Even if optional formats were captured.
    }

    [Fact]
    public void OptionalFormatFailure_PreservesOriginalText()
    {
        var snapshot = ClipboardGuard.CaptureSnapshot(true, (snap, format) =>
        {
            if (format != NativeMethods.CF_UNICODETEXT) throw new IOException();
            snap.Entries.Add(new ClipboardEntry
            {
                Format = format,
                Data = Encoding.Unicode.GetBytes("元の名前\0padding")
            });
        });
        Assert.NotNull(snapshot);
        Assert.Equal("元の名前", snapshot.OriginalText);
        Assert.Single(snapshot.Entries);
    }

    [Fact]
    public void ClipboardWithoutText_DoesNotRequireSyntheticTextEntry()
    {
        var snapshot = ClipboardGuard.CaptureSnapshot(false, (_, _) => { });
        Assert.NotNull(snapshot);
        Assert.Null(snapshot.OriginalText);
    }
}
