namespace MdSave.Core;

public static class NameNormalizer
{
    /// <summary>
    /// Trims the input and normalizes the trailing extension to exactly one
    /// lowercase ".md". Only the trailing ".md" chain is collapsed; interior
    /// occurrences are untouched.
    /// </summary>
    public static string Normalize(string input)
    {
        var s = input.Trim();
        while (EndsWithMd(s))
        {
            s = s[..^3];
            s = s.TrimEnd(); // tolerate "name .md"
        }
        if (s.Length == 0)
        {
            return string.Empty;
        }
        return s + ".md";
    }

    /// <summary>Returns null when valid, otherwise a short Japanese error message.</summary>
    public static string? Validate(string normalizedFileName, int maximumComponentLength = VolumeFileNameLimitProvider.FallbackMaximumComponentLength)
    {
        if (string.IsNullOrWhiteSpace(normalizedFileName))
        {
            return "ファイル名を入力してください";
        }

        if (ValidateNormalizedLength(normalizedFileName, maximumComponentLength) is { } lengthError)
        {
            return lengthError;
        }

        if (normalizedFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return "ファイル名に使用できない文字が含まれています";
        }

        var stem = Path.GetFileNameWithoutExtension(normalizedFileName);
        if (stem.EndsWith(".", StringComparison.Ordinal) || stem.EndsWith(" ", StringComparison.Ordinal))
        {
            return "ファイル名の末尾にピリオドまたは空白は使用できません";
        }

        var reservedStem = stem.Split('.')[0];
        if (IsReservedName(reservedStem))
        {
            return "この名前はWindowsの予約名のため使えません";
        }

        return null;
    }

    public static string? ValidateLength(string rawInput, int maximumComponentLength)
        => ValidateNormalizedLength(Normalize(rawInput), maximumComponentLength);

    private static string? ValidateNormalizedLength(string normalizedFileName, int maximumComponentLength)
    {
        if (maximumComponentLength <= 0)
        {
            maximumComponentLength = VolumeFileNameLimitProvider.FallbackMaximumComponentLength;
        }

        return normalizedFileName.Length > maximumComponentLength
            ? $"ファイル名が長すぎます（現在{normalizedFileName.Length}文字／上限{maximumComponentLength}文字、.mdを含む）。"
            : null;
    }

    private static bool EndsWithMd(string s)
        => s.Length >= 3 && s.EndsWith(".md", StringComparison.OrdinalIgnoreCase);

    private static bool IsReservedName(string stem)
    {
        if (stem.Length == 0)
        {
            return false;
        }

        switch (stem.ToUpperInvariant())
        {
            case "CON":
            case "PRN":
            case "AUX":
            case "NUL":
                return true;
        }

        // COM1-9 / LPT1-9 are reserved. COM10+ / LPT10+ are not.
        if (stem.Length == 4)
        {
            var prefix = stem[..3].ToUpperInvariant();
            var digit = stem[3];
            if (prefix is "COM" or "LPT" && digit is >= '1' and <= '9')
            {
                return true;
            }
        }

        return false;
    }
}
