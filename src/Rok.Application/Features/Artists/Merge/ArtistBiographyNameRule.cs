namespace Rok.Application.Features.Artists.Merge;

/// <summary>An artist offered to <see cref="ArtistBiographyNameRule"/>.</summary>
/// <param name="Id">Id of the artist.</param>
/// <param name="Name">Name of the artist in the library.</param>
/// <param name="Biography">Biography of the artist, null when it has none.</param>
public sealed record ArtistBiographyCandidate(long Id, string Name, string? Biography);

/// <summary>
/// Finds which spelling of an artist name the biographies use, to tell which of several close names is the right one.
/// Case is ignored, because the library stores names with a single capital, but accents and punctuation are kept:
/// they are what tell the names apart.
/// </summary>
public static class ArtistBiographyNameRule
{
    /// <summary>Shorter names are found by chance in any text.</summary>
    public const int MinNameLength = 3;

    /// <summary>Gives the only artist whose name is written as a whole word in one of the biographies.</summary>
    /// <param name="candidates">The artists that could be the same one.</param>
    /// <returns>The id of that artist, null when no name or more than one name is found.</returns>
    public static long? FindNamedArtist(IReadOnlyCollection<ArtistBiographyCandidate> candidates)
    {
        List<string> biographies = candidates
            .Select(c => c.Biography)
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b!)
            .ToList();

        if (biographies.Count == 0)
            return null;

        List<ArtistBiographyCandidate> found = candidates
            .Where(c => c.Name.Trim().Length >= MinNameLength && biographies.Any(b => ContainsWord(b, c.Name.Trim())))
            .ToList();

        List<ArtistBiographyCandidate> named = found
            .Where(c => !found.Any(other => IsInside(c.Name.Trim(), other.Name.Trim())))
            .ToList();

        return named.Count == 1 ? named[0].Id : null;
    }

    private static bool IsInside(string name, string other)
    {
        return other.Length > name.Length && other.Contains(name, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsWord(string text, string name)
    {
        int index = text.IndexOf(name, StringComparison.OrdinalIgnoreCase);

        while (index >= 0)
        {
            int end = index + name.Length;
            bool startsWord = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
            bool endsWord = end == text.Length || !char.IsLetterOrDigit(text[end]);

            if (startsWord && endsWord)
                return true;

            index = text.IndexOf(name, index + 1, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}