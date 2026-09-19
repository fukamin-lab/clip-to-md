using Xunit;
using MdSave.Core;

namespace MdSave.Tests;

public class NameNormalizerTests
{
    [Theory]
    [InlineData("result", "result.md")]
    [InlineData("result.md", "result.md")]
    [InlineData("result.MD", "result.md")]
    [InlineData("result.Md", "result.md")]
    [InlineData("result.md.md", "result.md")]
    [InlineData("result.MD.md", "result.md")]
    [InlineData("report.md.backup", "report.md.backup.md")]
    [InlineData("  result  ", "result.md")]
    [InlineData("\tresult\n", "result.md")]
    [InlineData(".md", "")]             // stem empty → Validate rejects later
    [InlineData("メモ.md", "メモ.md")]
    [InlineData("ノート.ＭＤ", "ノート.ＭＤ.md")] // full-width MD is not .md
    public void Normalize_CollapsesTrailingMdOnly(string input, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("test.md.md", "test.md")]   // repeated strip
    [InlineData("test.md.md.md", "test.md")]
    public void Normalize_Repeated(string input, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(input));
    }

    [Fact]
    public void Validate_AcceptsJapaneseAndDots()
    {
        Assert.Null(NameNormalizer.Validate("日本語のファイル名v2.md"));
        Assert.Null(NameNormalizer.Validate("report.backup.md"));
        Assert.Null(NameNormalizer.Validate("COM10.md")); // COM10 is not reserved
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a<b.md")]
    [InlineData("a>b.md")]
    [InlineData("a:b.md")]
    [InlineData("a\"b.md")]
    [InlineData("a/b.md")]
    [InlineData("a\\b.md")]
    [InlineData("a|b.md")]
    [InlineData("a?b.md")]
    [InlineData("a*b.md")]
    [InlineData("CON.md")]
    [InlineData("con.md")]
    [InlineData("NUL.md")]
    [InlineData("COM1.md")]
    [InlineData("LPT9.md")]
    [InlineData("AUX.MD")]
    public void Validate_RejectsInvalidNames(string name)
    {
        Assert.NotNull(NameNormalizer.Validate(name));
    }

    [Fact]
    public void Validate_TooLong()
    {
        var longName = new string('a', 300) + ".md";
        Assert.NotNull(NameNormalizer.Validate(longName));
    }
}
