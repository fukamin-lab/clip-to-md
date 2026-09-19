using Xunit;
using MdSave.Core;

namespace MdSave.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(), "MdSaveTests-" + Guid.NewGuid().ToString("N")[..8]);

    public TempDir() => Directory.CreateDirectory(Path);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch { }
    }
}

public class SaveServiceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveNew_ExceptionBeforeCreation_PreservesExistingFile(bool accessDenied)
    {
        using var dir = new TempDir();
        var path = System.IO.Path.Combine(dir.Path, "original.md");
        File.WriteAllText(path, "original");
        Exception failure = accessDenied
            ? new UnauthorizedAccessException()
            : new InvalidOperationException();

        var outcome = SaveService.SaveNew(dir.Path, "original.md", "replacement",
            new ThrowingLimitProvider(failure));

        Assert.False(outcome.Success);
        Assert.False(outcome.Conflict);
        Assert.Equal(SaveService.DescribeError(failure), outcome.Error);
        Assert.Equal("original", File.ReadAllText(path));
    }

    [Fact]
    public void SaveNew_EncodingExceptionAfterCreation_RemovesPartialFile()
    {
        using var dir = new TempDir();
        var outcome = SaveService.SaveNew(dir.Path, "partial.md", null!);

        Assert.False(outcome.Success);
        Assert.False(outcome.Conflict);
        Assert.NotNull(outcome.Error);
        Assert.Empty(Directory.GetFiles(dir.Path));
    }

    private sealed class ThrowingLimitProvider(Exception failure) : IFileNameLimitProvider
    {
        public int GetMaximumComponentLength(string directory) => throw failure;
    }

    [Fact]
    public void SaveNew_WritesUtf8NoBom_Exclusively()
    {
        using var dir = new TempDir();
        var outcome = SaveService.SaveNew(dir.Path, "ノート.md", "# 本文\n2行目");
        Assert.True(outcome.Success);
        var bytes = File.ReadAllBytes(System.IO.Path.Combine(dir.Path, "ノート.md"));
        Assert.NotEqual(0xEF, bytes[0]); // no BOM
        Assert.Equal("# 本文\n2行目", System.Text.Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void SaveNew_ExistingFile_ReturnsConflict()
    {
        using var dir = new TempDir();
        var outcome1 = SaveService.SaveNew(dir.Path, "x.md", "one");
        var outcome2 = SaveService.SaveNew(dir.Path, "x.md", "two");
        Assert.True(outcome1.Success);
        Assert.False(outcome2.Success);
        Assert.True(outcome2.Conflict);
        Assert.Equal("one", File.ReadAllText(System.IO.Path.Combine(dir.Path, "x.md"))); // untouched
    }

    [Fact]
    public void ResolveKeepBoth_FindsLowestUnused()
    {
        using var dir = new TempDir();
        File.WriteAllText(System.IO.Path.Combine(dir.Path, "result.md"), "");
        Assert.Equal("result (2).md", SaveService.ResolveKeepBothName(dir.Path, "result.md"));

        File.WriteAllText(System.IO.Path.Combine(dir.Path, "result (2).md"), "");
        File.WriteAllText(System.IO.Path.Combine(dir.Path, "result (4).md"), ""); // gap must be skipped? spec: smallest UNUSED → (3)
        Assert.Equal("result (3).md", SaveService.ResolveKeepBothName(dir.Path, "result.md"));
    }

    [Fact]
    public void ResolveKeepBoth_SkipsDirectoryWithSameName()
    {
        using var dir = new TempDir();
        File.WriteAllText(System.IO.Path.Combine(dir.Path, "doc.md"), "");
        Directory.CreateDirectory(System.IO.Path.Combine(dir.Path, "doc (2).md"));
        Assert.Equal("doc (3).md", SaveService.ResolveKeepBothName(dir.Path, "doc.md"));
    }

    [Fact]
    public void ReplaceExisting_OverwritesAtomically_AndCleansTemp()
    {
        using var dir = new TempDir();
        var path = System.IO.Path.Combine(dir.Path, "doc.md");
        File.WriteAllText(path, "old");
        var outcome = SaveService.ReplaceExisting(path, "new content");
        Assert.True(outcome.Success);
        Assert.Equal("new content", File.ReadAllText(path));
        Assert.DoesNotContain(Directory.GetFiles(dir.Path), f => f.Contains(SaveService.TempSuffix));
    }

    [Fact]
    public void ReplaceExisting_LockedTarget_KeepsOriginalIntact()
    {
        using var dir = new TempDir();
        var path = System.IO.Path.Combine(dir.Path, "doc.md");
        File.WriteAllText(path, "original");

        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) // exclusive lock
        {
            var outcome = SaveService.ReplaceExisting(path, "should not land");
            Assert.False(outcome.Success);
            Assert.NotNull(outcome.Error);
        }
        Assert.Equal("original", File.ReadAllText(path)); // never truncated/corrupted
        Assert.DoesNotContain(Directory.GetFiles(dir.Path), f => f.Contains(SaveService.TempSuffix));
    }

    [Fact]
    public void ReplaceExisting_PreservesUnrelatedFileAtLegacyTempName()
    {
        using var dir = new TempDir();
        var path = System.IO.Path.Combine(dir.Path, "doc.md");
        File.WriteAllText(path, "original");
        File.WriteAllText(path + SaveService.TempSuffix, "unrelated data");

        var outcome = SaveService.ReplaceExisting(path, "replacement");

        Assert.True(outcome.Success);
        Assert.Equal("replacement", File.ReadAllText(path));
        Assert.Equal("unrelated data", File.ReadAllText(path + SaveService.TempSuffix));
        Assert.Equal(2, Directory.GetFiles(dir.Path).Length);
    }

    [Fact]
    public void ReplaceExisting_MaximumLengthName_DoesNotAppendToTargetName()
    {
        using var dir = new TempDir();
        var path = System.IO.Path.Combine(dir.Path, new string('a', 252) + ".md");
        File.WriteAllText(path, "original");

        Assert.True(SaveService.ReplaceExisting(path, "replacement").Success);
        Assert.Equal("replacement", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(dir.Path));
    }

    [Fact]
    public void ReplaceExisting_EncodingFailure_PreservesOriginalAndCleansOwnedTemp()
    {
        using var dir = new TempDir();
        var path = System.IO.Path.Combine(dir.Path, "doc.md");
        File.WriteAllText(path, "original");

        Assert.False(SaveService.ReplaceExisting(path, null!).Success);
        Assert.Equal("original", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(dir.Path));
    }

    [Fact]
    public void SaveNew_MissingDirectory_MapsError()
    {
        var missing = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MdSave-missing-" + Guid.NewGuid().ToString("N")[..8]);
        var outcome = SaveService.SaveNew(missing, "a.md", "x");
        Assert.False(outcome.Success);
        Assert.False(outcome.Conflict);
        Assert.NotNull(outcome.Error);
    }
}
