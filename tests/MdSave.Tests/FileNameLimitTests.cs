using MdSave.Core;
using Xunit;

namespace MdSave.Tests;

public sealed class FileNameLimitTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void LengthCheck_NonPositiveLimit_UsesFallback(int limit)
    {
        Assert.Null(NameNormalizer.ValidateLength(new string('a', 252), limit));
        var raw = new string('a', 253);
        Assert.Equal(NameNormalizer.Validate(NameNormalizer.Normalize(raw), 255),
            NameNormalizer.ValidateLength(raw, limit));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(".MD.md")]
    [InlineData("CON")]
    [InlineData("a?b")]
    public void LengthCheck_DoesNotReportOtherValidationErrors(string raw)
    {
        Assert.NotNull(NameNormalizer.Validate(NameNormalizer.Normalize(raw), 255));
        Assert.Null(NameNormalizer.ValidateLength(raw, 255));
    }

    [Fact]
    public void LengthCheck_TooLongInvalidName_KeepsLengthErrorPriority()
    {
        const string raw = "a?b.MD.md";
        Assert.Equal("ファイル名が長すぎます（現在6文字／上限5文字、.mdを含む）。",
            NameNormalizer.ValidateLength(raw, 5));
        Assert.Equal(NameNormalizer.Validate(NameNormalizer.Normalize(raw), 5),
            NameNormalizer.ValidateLength(raw, 5));
    }

    [Fact]
    public void Boundary_252StemPlusMd_Passes_And253Fails()
    {
        Assert.Null(NameNormalizer.Validate(NameNormalizer.Normalize(new string('a', 252)), 255));

        var error = NameNormalizer.Validate(NameNormalizer.Normalize(new string('a', 253)), 255);
        Assert.NotNull(error);
        Assert.Contains("現在256文字／上限255文字", error);
    }

    [Theory]
    [InlineData(".md")]
    [InlineData(".MD")]
    [InlineData(".md.md")]
    public void Boundary_NormalizesMdChainBeforeCounting(string extension)
    {
        var input = new string('a', 252) + extension;
        var normalized = NameNormalizer.Normalize(input);

        Assert.Equal(255, normalized.Length);
        Assert.Null(NameNormalizer.Validate(normalized, 255));
    }

    [Fact]
    public void TooLong_IsNotTruncated_AndSaveDoesNotCreateFile()
    {
        var raw = new string('a', 253);
        var normalized = NameNormalizer.Normalize(raw);
        Assert.Equal(256, normalized.Length);
        Assert.NotNull(NameNormalizer.Validate(normalized, 255));

        using var dir = new TempDir();
        var outcome = SaveService.SaveNew(dir.Path, normalized, "body");
        Assert.False(outcome.Success);
        Assert.Empty(Directory.GetFiles(dir.Path));
    }

    [Fact]
    public void CustomLimit_UsesUtf16CodeUnitsIncludingSurrogatePairs()
    {
        var name = new string('a', 96) + "😀"; // 98 UTF-16 code units before .md
        var normalized = NameNormalizer.Normalize(name);
        Assert.Equal(101, normalized.Length);
        Assert.NotNull(NameNormalizer.Validate(normalized, 100));
        Assert.Null(NameNormalizer.Validate(normalized, 101));
    }

    [Fact]
    public void PasteLengthCheck_UsesNormalizedMdFileName()
    {
        var accepted = new string('日', 252) + ".MD";
        var rejected = new string('日', 253) + ".md";

        Assert.Null(NameNormalizer.ValidateLength(accepted, 255));
        Assert.NotNull(NameNormalizer.ValidateLength(rejected, 255));
    }

    [Fact]
    public void VolumeProvider_FallsBackTo255_WhenNativeLookupFails()
    {
        var provider = new VolumeFileNameLimitProvider(_ => null);
        Assert.Equal(255, provider.GetMaximumComponentLength(@"C:\missing"));
    }

    [Fact]
    public void VolumeProvider_UsesProvidedLimit_OnEachSaveFolderLookup()
    {
        var calls = new List<string>();
        var provider = new VolumeFileNameLimitProvider(folder =>
        {
            calls.Add(folder);
            return folder.EndsWith("one", StringComparison.Ordinal) ? 100 : 200;
        });

        Assert.Equal(100, provider.GetMaximumComponentLength(@"C:\one"));
        Assert.Equal(200, provider.GetMaximumComponentLength(@"C:\two"));
        Assert.Equal(2, calls.Count);
    }
}
