using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// Compares two artists to tell whether they are likely the same one.
/// </summary>
public static partial class ArtistMergeEvidenceRules
{
    private const long DurationTolerance = 10;
    private const int MaxCommonTitles = 5;
    private const string LeadingArticle = "the ";

    /// <summary>
    /// Normalizes a track title for comparison: lower case, no accent, no parenthesised or bracketed part, no punctuation, single spaces.
    /// </summary>
    /// <param name="title">Title to normalize.</param>
    /// <returns>The normalized title, empty when nothing is left.</returns>
    public static string NormalizeTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return string.Empty;

        string text = RemoveAccents(title.ToLowerInvariant());
        text = BracketedPart().Replace(text, " ");

        StringBuilder builder = new(text.Length);

        foreach (char c in text)
            builder.Append(char.IsLetterOrDigit(c) ? c : ' ');

        return Whitespace().Replace(builder.ToString(), " ").Trim();
    }

    /// <summary>
    /// Tells whether two artist names are the same once case, accents, a leading "the" and every non letter or digit character are ignored.
    /// </summary>
    /// <param name="a">First name.</param>
    /// <param name="b">Second name.</param>
    /// <returns><c>true</c> when the names are close.</returns>
    public static bool AreNamesClose(string a, string b)
    {
        string first = NameKey(a);
        string second = NameKey(b);

        return first.Length > 0 && first == second;
    }

    /// <summary>
    /// Tells how likely two artists are the same one, from their names and the titles and durations of their tracks.
    /// </summary>
    /// <param name="sourceName">Name of the artist that disappears.</param>
    /// <param name="targetName">Name of the artist that stays.</param>
    /// <param name="sourceTracks">Titles and durations in seconds of the tracks of the artist that disappears.</param>
    /// <param name="targetTracks">Titles and durations in seconds of the tracks of the artist that stays.</param>
    /// <returns><see cref="EArtistMergeLikeness.Probable"/> when a title is shared, else <see cref="EArtistMergeLikeness.Possible"/> when the names are close, else <see cref="EArtistMergeLikeness.None"/>.</returns>
    public static ArtistMergeEvidence Evaluate(string sourceName, string targetName, IReadOnlyList<(string Title, long Duration)> sourceTracks, IReadOnlyList<(string Title, long Duration)> targetTracks)
    {
        ILookup<string, long> targetDurations = targetTracks
            .Select(t => (Key: NormalizeTitle(t.Title), t.Duration))
            .Where(t => t.Key.Length > 0)
            .ToLookup(t => t.Key, t => t.Duration);

        Dictionary<string, ArtistMergeCommonTitle> common = [];

        foreach ((string title, long duration) in sourceTracks)
        {
            string key = NormalizeTitle(title);

            if (key.Length == 0 || common.ContainsKey(key))
                continue;

            foreach (long targetDuration in targetDurations[key])
            {
                if (AreDurationsClose(duration, targetDuration))
                {
                    common[key] = new ArtistMergeCommonTitle(title, duration, targetDuration);

                    break;
                }
            }
        }

        List<ArtistMergeCommonTitle> titles = common.Values
            .OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
            .Take(MaxCommonTitles)
            .ToList();

        EArtistMergeLikeness likeness = titles.Count > 0
            ? EArtistMergeLikeness.Probable
            : AreNamesClose(sourceName, targetName) ? EArtistMergeLikeness.Possible : EArtistMergeLikeness.None;

        return new ArtistMergeEvidence(likeness, titles);
    }

    private static bool AreDurationsClose(long first, long second)
    {
        if (first == 0 || second == 0)
            return true;

        return Math.Abs(first - second) <= DurationTolerance;
    }

    private static string NameKey(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        string text = RemoveAccents(name.ToLowerInvariant()).Trim();

        if (text.StartsWith(LeadingArticle, StringComparison.Ordinal))
            text = text[LeadingArticle.Length..];

        return new string(text.Where(char.IsLetterOrDigit).ToArray());
    }

    private static string RemoveAccents(string text)
    {
        string decomposed = text.Normalize(NormalizationForm.FormD);
        StringBuilder builder = new(decomposed.Length);

        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]")]
    private static partial Regex BracketedPart();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}