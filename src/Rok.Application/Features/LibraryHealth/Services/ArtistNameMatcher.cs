using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>Finds artists whose names collide once normalized, or differ by a single edit.</summary>
public static class ArtistNameMatcher
{
    private const int MinKeyLengthForNearMatch = 5;

    /// <summary>Returns the probable groups (same key) followed by the to-check pairs (one edit apart).</summary>
    public static IReadOnlyList<ArtistNameGroup> Match(IEnumerable<HealthArtistRow> artists)
    {
        var byKey = new Dictionary<string, List<ArtistNameEntry>>();

        foreach (var artist in artists)
        {
            var key = ArtistNameNormalizer.Normalize(artist.Name);

            if (key.Length == 0)
            {
                continue;
            }

            if (!byKey.TryGetValue(key, out var entries))
            {
                entries = [];
                byKey[key] = entries;
            }

            entries.Add(new ArtistNameEntry(artist.Id, artist.Name, artist.TrackCount, artist.RenamePendingFrom));
        }

        var result = new List<ArtistNameGroup>();

        foreach (var entries in byKey.Values.Where(e => e.Count >= 2))
        {
            result.Add(new ArtistNameGroup(EArtistNameMatch.Probable, Sort(entries)));
        }

        result.AddRange(FindNearPairs(byKey));

        return result;
    }

    /// <summary>Tells whether two strings are at an edit distance of exactly one.</summary>
    public static bool IsWithinOneEdit(string a, string b)
    {
        var lengthGap = a.Length - b.Length;

        if (lengthGap is < -1 or > 1)
        {
            return false;
        }

        var shorter = a.Length <= b.Length ? a : b;
        var longer = a.Length <= b.Length ? b : a;
        var i = 0;

        while (i < shorter.Length && shorter[i] == longer[i])
        {
            i++;
        }

        if (i == shorter.Length)
        {
            return longer.Length != shorter.Length;
        }

        if (shorter.Length == longer.Length)
        {
            return shorter.AsSpan(i + 1).SequenceEqual(longer.AsSpan(i + 1));
        }

        return shorter.AsSpan(i).SequenceEqual(longer.AsSpan(i + 1));
    }

    private static List<ArtistNameGroup> FindNearPairs(Dictionary<string, List<ArtistNameEntry>> byKey)
    {
        var byLength = byKey.Keys
            .Where(k => k.Length >= MinKeyLengthForNearMatch)
            .GroupBy(k => k.Length)
            .ToDictionary(g => g.Key, g => g.ToList());

        var pairs = new List<ArtistNameGroup>();

        foreach (var (length, keys) in byLength)
        {
            byLength.TryGetValue(length + 1, out var longerKeys);

            for (var i = 0; i < keys.Count; i++)
            {
                for (var j = i + 1; j < keys.Count; j++)
                {
                    AddIfNear(pairs, byKey, keys[i], keys[j]);
                }

                if (longerKeys is null)
                {
                    continue;
                }

                foreach (var longerKey in longerKeys)
                {
                    AddIfNear(pairs, byKey, keys[i], longerKey);
                }
            }
        }

        return pairs;
    }

    private static void AddIfNear(
        List<ArtistNameGroup> pairs,
        Dictionary<string, List<ArtistNameEntry>> byKey,
        string first,
        string second)
    {
        if (!IsWithinOneEdit(first, second))
        {
            return;
        }

        var entries = byKey[first].Concat(byKey[second]).ToList();
        pairs.Add(new ArtistNameGroup(EArtistNameMatch.ToCheck, Sort(entries)));
    }

    private static List<ArtistNameEntry> Sort(List<ArtistNameEntry> entries)
    {
        return entries
            .OrderByDescending(e => e.TrackCount)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}