using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>Compares track and album titles written by different rippers.</summary>
public static partial class TitleMatcher
{
    /// <summary>
    /// Lower-cases, removes accents, drops the decorations a ripper adds ("(Live)", "[Explicit]", "(Remastered 2011)"…),
    /// treats "No." and "#" alike and keeps letters and digits only.
    /// </summary>
    public static string NormalizeTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return string.Empty;

        string text = DecorationRegex().Replace(title, " ");
        text = NumberSignRegex().Replace(text, " no ");

        return Simplify(text);
    }

    /// <summary>
    /// The title to write in the tag: every part in brackets or parentheses that follows some text is dropped
    /// ("(Remastered)", "[Explicit]", "(feat. X)"…). A part that opens the title, as in "(Anesthesia) Pulling Teeth", is kept.
    /// </summary>
    public static string CleanTitle(string title)
    {
        string cleaned = title;
        string previous;

        do
        {
            previous = cleaned;
            cleaned = BracketedPartRegex().Replace(cleaned, string.Empty);
        }
        while (cleaned != previous);

        cleaned = SpacesRegex().Replace(cleaned, " ").Trim();

        return cleaned.Length == 0 ? title.Trim() : cleaned;
    }

    /// <summary>Like <see cref="NormalizeTitle"/>, but also drops every trailing bracketed part ("(Deluxe Edition)", "(Live in Europe)").</summary>
    public static string NormalizeAlbum(string? album)
    {
        if (string.IsNullOrWhiteSpace(album))
            return string.Empty;

        string text = album;
        string previous;

        do
        {
            previous = text;
            text = TrailingBracketRegex().Replace(text, string.Empty);
        }
        while (text != previous);

        return NormalizeTitle(text.Length == 0 ? album : text);
    }

    /// <summary>Similarity of two normalized titles, from 0 (nothing in common) to 1 (identical).</summary>
    public static double Similarity(string left, string right)
    {
        if (left.Length == 0 || right.Length == 0)
            return 0;

        if (left == right)
            return 1;

        double ratio = 1 - ((double)Levenshtein(left, right) / Math.Max(left.Length, right.Length));

        string shorter = left.Length <= right.Length ? left : right;
        string longer = ReferenceEquals(shorter, left) ? right : left;

        if (shorter.Length >= 6 && longer.StartsWith(shorter, StringComparison.Ordinal))
            return Math.Max(ratio, 0.85);

        return ratio;
    }

    private static string Simplify(string text)
    {
        string decomposed = text.Normalize(NormalizationForm.FormD);
        StringBuilder builder = new(decomposed.Length);
        bool pendingSpace = false;

        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(c))
            {
                if (pendingSpace && builder.Length > 0)
                    builder.Append(' ');

                builder.Append(char.ToLowerInvariant(c));
                pendingSpace = false;
            }
            else if (c is not '\'' and not '’')
            {
                pendingSpace = true;
            }
        }

        return builder.ToString();
    }

    private static int Levenshtein(string left, string right)
    {
        int[] previous = new int[right.Length + 1];
        int[] current = new int[right.Length + 1];

        for (int j = 0; j <= right.Length; j++)
            previous[j] = j;

        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;

            for (int j = 1; j <= right.Length; j++)
            {
                int cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }

    [GeneratedRegex(@"[\(\[]\s*(live|explicit|clean|bonus( track)?|album version|single version|radio edit|remaster(ed)?[^\)\]]*|\d{4} remaster(ed)?[^\)\]]*)\s*[\)\]]", RegexOptions.IgnoreCase)]
    private static partial Regex DecorationRegex();

    [GeneratedRegex(@"(\bno\.\s*|#\s*)(?=\d)", RegexOptions.IgnoreCase)]
    private static partial Regex NumberSignRegex();

    [GeneratedRegex(@"(?<=\S[^\(\[]*?)\s*[\(\[][^\(\)\[\]]*[\)\]]")]
    private static partial Regex BracketedPartRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex SpacesRegex();

    [GeneratedRegex(@"\s*[\(\[][^\(\)\[\]]*[\)\]]\s*$")]
    private static partial Regex TrailingBracketRegex();
}