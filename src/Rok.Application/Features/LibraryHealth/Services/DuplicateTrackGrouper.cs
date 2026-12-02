using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>Groups tracks sharing an artist, a title and a duration within two seconds.</summary>
public static class DuplicateTrackGrouper
{
    private const long MaxDurationGap = 2;

    /// <summary>Builds the duplicate groups of the given tracks.</summary>
    public static IReadOnlyList<DuplicateGroup> Group(IEnumerable<HealthTrackRow> tracks)
    {
        var buckets = new Dictionary<(long ArtistId, string Title), List<HealthTrackRow>>();

        foreach (var track in tracks)
        {
            if (track.ArtistId is not { } artistId || string.IsNullOrWhiteSpace(track.Title))
            {
                continue;
            }

            var key = (artistId, track.Title.Trim().ToLowerInvariant());

            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = [];
                buckets[key] = bucket;
            }

            bucket.Add(track);
        }

        var groups = new List<DuplicateGroup>();

        foreach (var bucket in buckets.Values)
        {
            if (bucket.Count < 2)
            {
                continue;
            }

            foreach (var members in SplitByDuration(bucket))
            {
                if (members.Count >= 2)
                {
                    groups.Add(BuildGroup(members));
                }
            }
        }

        return groups
            .OrderBy(g => g.ArtistName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<List<HealthTrackRow>> SplitByDuration(List<HealthTrackRow> bucket)
    {
        var sorted = bucket.OrderBy(t => t.Duration).ToList();
        var result = new List<List<HealthTrackRow>>();
        var current = new List<HealthTrackRow> { sorted[0] };

        for (var i = 1; i < sorted.Count; i++)
        {
            if (sorted[i].Duration - sorted[i - 1].Duration <= MaxDurationGap)
            {
                current.Add(sorted[i]);
                continue;
            }

            result.Add(current);
            current = [sorted[i]];
        }

        result.Add(current);

        return result;
    }

    private static DuplicateGroup BuildGroup(List<HealthTrackRow> members)
    {
        var bestId = BestQualityPicker.Pick(members);
        var first = members[0];

        var files = members
            .Select(t => new DuplicateFile(
                t.Id,
                t.MusicFile,
                t.AlbumId,
                t.AlbumName,
                Path.GetExtension(t.MusicFile).TrimStart('.').ToUpperInvariant(),
                BestQualityPicker.IsLossless(t.MusicFile),
                t.Bitrate,
                t.Size,
                t.SampleRate,
                t.BitsPerSample,
                bestId == t.Id))
            .ToList();

        return new DuplicateGroup(first.Title.Trim(), first.ArtistId!.Value, first.ArtistName, Classify(members), files);
    }

    private static EDuplicateCategory Classify(List<HealthTrackRow> members)
    {
        var sameAlbum = members
            .Where(t => t.AlbumId.HasValue)
            .GroupBy(t => t.AlbumId)
            .Any(g => g.Count() >= 2);

        if (sameAlbum)
        {
            return EDuplicateCategory.SameAlbum;
        }

        var special = members.Any(t => t.AlbumIsBestOf || t.AlbumIsLive || t.AlbumIsCompilation || t.IsLive);

        return special ? EDuplicateCategory.BestOfLiveCompilation : EDuplicateCategory.OtherAlbums;
    }
}