using System.Diagnostics.CodeAnalysis;
using Rok.Shared.Enums;

namespace Rok.Shared.Text;

/// <summary>
/// Pure display-time capitalization of track titles and album names.
/// </summary>
public static class TitleCasing
{
    private const string SystemLanguage = "System";

    private static readonly HashSet<string> MinorWords = new(StringComparer.Ordinal)
    {
        "a", "an", "the", "and", "but", "or", "nor", "for", "so", "yet", "as", "at", "by", "in",
        "of", "off", "on", "per", "to", "up", "via", "vs"
    };

    private static readonly string[] PreservedContractions = ["I'm", "I'll", "I've", "I'd"];

    private static readonly string[] FeatMarkers = ["feat.", "ft."];

    private static readonly (int Value, string Symbol)[] RomanTable =
    [
        (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"),
        (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")
    ];

    /// <summary>
    /// Applies the capitalization <paramref name="mode"/> to <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The raw title or album name.</param>
    /// <param name="mode">The capitalization to apply.</param>
    /// <returns>
    /// The transformed text. Null, blank, all-uppercase values and <see cref="ETitleCasing.AsTagged"/>
    /// return <paramref name="value"/> unchanged.
    /// </returns>
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Apply(string? value, ETitleCasing mode)
    {
        if (mode == ETitleCasing.AsTagged || string.IsNullOrWhiteSpace(value))
            return value;

        if (IsAllUpper(value))
            return value;

        var words = value.Split(' ');
        var featIndex = FindFeatMarker(words);
        var processedCount = featIndex < 0 ? words.Length : featIndex;
        var lastIndex = FindLastNonEmpty(words, processedCount);
        var segmentStart = true;

        for (var i = 0; i < processedCount; i++)
        {
            var word = words[i];

            if (word.Length == 0)
                continue;

            words[i] = TransformWord(word, mode, segmentStart, i == lastIndex);
            segmentStart = word[^1] == ':' || word == "-";
        }

        var result = string.Join(' ', words);

        return string.Equals(result, value, StringComparison.Ordinal) ? value : result;
    }

    /// <summary>
    /// Resolves the capitalization mode actually used for display.
    /// </summary>
    /// <param name="choice">The explicit user choice, or null when none was made.</param>
    /// <param name="optionLanguage">The language set in the app options ("System" or null for the system language).</param>
    /// <param name="uiLanguage">The language negotiated by the UI.</param>
    /// <returns>The explicit choice if any, otherwise Title Case for English and Sentence case for any other language.</returns>
    public static ETitleCasing ResolveEffective(ETitleCasing? choice, string? optionLanguage, string? uiLanguage)
    {
        if (choice.HasValue)
            return choice.Value;

        var language = !string.IsNullOrWhiteSpace(optionLanguage)
                       && !string.Equals(optionLanguage, SystemLanguage, StringComparison.OrdinalIgnoreCase)
            ? optionLanguage
            : uiLanguage;

        if (string.IsNullOrWhiteSpace(language))
            return ETitleCasing.SentenceCase;

        return LanguageHelpers.NormalizeLanguageCode(language) == "en"
            ? ETitleCasing.TitleCase
            : ETitleCasing.SentenceCase;
    }

    private static string TransformWord(string word, ETitleCasing mode, bool segmentStart, bool isLast)
    {
        var first = IndexOfFirstLetter(word);

        if (first < 0 || IsPreserved(word))
            return word;

        if (mode == ETitleCasing.TitleCase)
        {
            var startsSegment = segmentStart || word.AsSpan(0, first).Contains('(');

            if (!startsSegment && !isLast && MinorWords.Contains(GetCore(word).ToLowerInvariant()))
                return word.ToLowerInvariant();

            return UpperAt(word, first);
        }

        var lowered = word.ToLowerInvariant();

        return segmentStart ? UpperAt(lowered, first) : lowered;
    }

    private static string UpperAt(string word, int index)
    {
        var upper = char.ToUpperInvariant(word[index]);

        if (upper == word[index])
            return word;

        return string.Concat(word.AsSpan(0, index), new ReadOnlySpan<char>(in upper), word.AsSpan(index + 1));
    }

    private static bool IsAllUpper(string value)
    {
        var hasLetter = false;

        foreach (var c in value)
        {
            if (char.IsLower(c))
                return false;

            if (char.IsUpper(c))
                hasLetter = true;
        }

        return hasLetter;
    }

    private static int FindFeatMarker(string[] words)
    {
        for (var i = 0; i < words.Length; i++)
        {
            var marker = words[i].AsSpan().TrimStart("([");

            foreach (var featMarker in FeatMarkers)
            {
                if (marker.Equals(featMarker, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }

        return -1;
    }

    private static int FindLastNonEmpty(string[] words, int count)
    {
        for (var i = count - 1; i >= 0; i--)
        {
            if (words[i].Length > 0)
                return i;
        }

        return -1;
    }

    private static int IndexOfFirstLetter(string word)
    {
        for (var i = 0; i < word.Length; i++)
        {
            if (char.IsLetter(word[i]))
                return i;
        }

        return -1;
    }

    private static string GetCore(string word)
    {
        var start = 0;
        var end = word.Length - 1;

        while (start <= end && !char.IsLetterOrDigit(word[start]))
            start++;

        while (end >= start && !char.IsLetterOrDigit(word[end]))
            end--;

        return word.Substring(start, end - start + 1);
    }

    private static bool IsPreserved(string word)
    {
        foreach (var c in word)
        {
            if (char.IsDigit(c) || c == '/' || c == '&')
                return true;
        }

        var core = GetCore(word);

        if (core == "I" || Array.IndexOf(PreservedContractions, core) >= 0)
            return true;

        if (IsDottedAcronym(core) || HasInternalCapital(core))
            return true;

        if (!IsAllUpperLetters(core))
            return false;

        return core.Length is >= 2 and <= 4 || IsRomanNumeral(core);
    }

    private static bool IsDottedAcronym(string core)
    {
        if (!core.Contains('.'))
            return false;

        var parts = core.Split('.');

        if (parts.Length < 2)
            return false;

        foreach (var part in parts)
        {
            if (part.Length != 1 || !char.IsLetter(part[0]))
                return false;
        }

        return true;
    }

    private static bool HasInternalCapital(string core)
    {
        var seenFirstLetter = false;
        var hasLower = false;
        var hasInternalUpper = false;

        foreach (var c in core)
        {
            if (!char.IsLetter(c))
                continue;

            if (char.IsLower(c))
                hasLower = true;

            if (seenFirstLetter && char.IsUpper(c))
                hasInternalUpper = true;

            seenFirstLetter = true;
        }

        return hasLower && hasInternalUpper;
    }

    private static bool IsAllUpperLetters(string core)
    {
        if (core.Length == 0)
            return false;

        foreach (var c in core)
        {
            if (!char.IsLetter(c) || !char.IsUpper(c))
                return false;
        }

        return true;
    }

    private static bool IsRomanNumeral(string core)
    {
        if (core.Length < 2)
            return false;

        var total = 0;

        for (var i = 0; i < core.Length; i++)
        {
            var value = RomanValue(core[i]);

            if (value == 0)
                return false;

            var next = i + 1 < core.Length ? RomanValue(core[i + 1]) : 0;
            total += value < next ? -value : value;
        }

        return total is > 0 and < 4000 && string.Equals(ToRoman(total), core, StringComparison.Ordinal);
    }

    private static int RomanValue(char c)
    {
        return c switch
        {
            'I' => 1,
            'V' => 5,
            'X' => 10,
            'L' => 50,
            'C' => 100,
            'D' => 500,
            'M' => 1000,
            _ => 0
        };
    }

    private static string ToRoman(int number)
    {
        var builder = new System.Text.StringBuilder();

        foreach (var (value, symbol) in RomanTable)
        {
            while (number >= value)
            {
                builder.Append(symbol);
                number -= value;
            }
        }

        return builder.ToString();
    }
}