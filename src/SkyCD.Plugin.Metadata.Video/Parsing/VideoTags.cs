using System;
using System.Collections.Generic;

namespace SkyCD.Plugin.Metadata.Video.Parsing;

internal static class VideoTags
{
    public const int MaxTextLength = 512;
    public const int MaxSubtitleStreams = 64;
    public const int MaxSubtitleLanguages = 32;
    public const int MaxChapters = 512;

    public static string? Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var cleaned = value.Replace("\0", string.Empty).Trim();
        if (cleaned.Length == 0)
        {
            return null;
        }

        return cleaned.Length > MaxTextLength ? cleaned[..MaxTextLength] : cleaned;
    }

    public static long? ParseYear(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        for (var index = 0; index + 4 <= value.Length; index++)
        {
            if (!char.IsAsciiDigit(value[index]) || !char.IsAsciiDigit(value[index + 1]) ||
                !char.IsAsciiDigit(value[index + 2]) || !char.IsAsciiDigit(value[index + 3]))
            {
                index += 3;
                continue;
            }

            if (int.TryParse(value.AsSpan(index, 4), out var year) && year is >= 1000 and <= 9999)
            {
                return year;
            }
        }

        return null;
    }

    public static string? NormalizeLanguage(string? value)
    {
        var cleaned = Clean(value);
        if (cleaned is null)
        {
            return null;
        }

        return cleaned.Equals("und", StringComparison.OrdinalIgnoreCase) ||
               cleaned.Equals("undetermined", StringComparison.OrdinalIgnoreCase) ||
               cleaned.Equals("unknown", StringComparison.OrdinalIgnoreCase)
            ? null
            : cleaned;
    }

    public static void AddLanguage(List<string> languages, string? language)
    {
        var normalized = NormalizeLanguage(language);
        if (normalized is null || languages.Count >= MaxSubtitleLanguages)
        {
            return;
        }

        foreach (var existing in languages)
        {
            if (existing.Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        languages.Add(normalized);
    }
}
