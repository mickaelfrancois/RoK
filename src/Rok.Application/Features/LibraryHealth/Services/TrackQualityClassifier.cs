using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>
/// Finds the albums holding files of poor quality: lossy files under 128 kb/s, lossy files at 128 kb/s and lossless
/// files whose bitrate is too low to be genuine.
/// </summary>
public static class TrackQualityClassifier
{
    /// <summary>Bitrate, in kilobits per second, under which a lossy file is of low quality.</summary>
    public const int MediumKbps = 128;

    /// <summary>Bitrate, in kilobits per second, under which a lossless file is suspect.</summary>
    public const int SuspectLosslessKbps = 200;

    private const double BitsPerKilobit = 1000d;

    /// <summary>Converts a bitrate stored in bits per second to kilobits per second.</summary>
    /// <param name="bitrate">The bitrate in bits per second.</param>
    /// <returns>The rounded bitrate in kilobits per second.</returns>
    public static int Kbps(int bitrate) => (int)Math.Round(bitrate / BitsPerKilobit);

    /// <summary>Gives the quality issue of a track.</summary>
    /// <param name="track">The track.</param>
    /// <returns>The issue, or <see langword="null"/> when the file is fine or its bitrate is unknown.</returns>
    public static EQualityIssueKind? Classify(HealthTrackRow track)
    {
        if (track.Bitrate <= 0)
        {
            return null;
        }

        var kbps = Kbps(track.Bitrate);

        if (BestQualityPicker.IsLossless(track.MusicFile))
        {
            return kbps < SuspectLosslessKbps ? EQualityIssueKind.SuspectLossless : null;
        }

        if (kbps < MediumKbps)
        {
            return EQualityIssueKind.Low;
        }

        return kbps == MediumKbps ? EQualityIssueKind.Medium : null;
    }

    /// <summary>
    /// Builds the album rows. An album is listed as low when one of its tracks is low, as medium only when none is
    /// low, and as suspect lossless whatever its other tracks.
    /// </summary>
    /// <param name="tracks">The tracks of the library.</param>
    /// <param name="albums">The albums of the library; an album without an artist of its own is a compilation.</param>
    /// <returns>The rows, by kind, then by affected tracks descending, then by album name.</returns>
    public static IReadOnlyList<LowQualityAlbum> FindAlbums(IEnumerable<HealthTrackRow> tracks, IEnumerable<HealthAlbumRow> albums)
    {
        var rows = new List<LowQualityAlbum>();
        var albumRows = albums.ToDictionary(album => album.Id);

        foreach (var album in tracks.GroupBy(track => track.AlbumId))
        {
            var members = album.ToList();
            var albumRow = album.Key is { } albumId ? albumRows.GetValueOrDefault(albumId) : null;
            var kinds = members.Select(track => (Track: track, Kind: Classify(track))).ToList();
            var low = Affected(kinds, EQualityIssueKind.Low);
            var medium = Affected(kinds, EQualityIssueKind.Medium);
            var suspect = Affected(kinds, EQualityIssueKind.SuspectLossless);

            if (low.Count > 0)
            {
                rows.Add(BuildRow(EQualityIssueKind.Low, album.Key, albumRow, members, low));
            }
            else if (medium.Count > 0)
            {
                rows.Add(BuildRow(EQualityIssueKind.Medium, album.Key, albumRow, members, medium));
            }

            if (suspect.Count > 0)
            {
                rows.Add(BuildRow(EQualityIssueKind.SuspectLossless, album.Key, albumRow, members, suspect));
            }
        }

        return rows
            .OrderBy(row => row.Kind)
            .ThenByDescending(row => row.AffectedCount)
            .ThenBy(row => row.AlbumName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<HealthTrackRow> Affected(List<(HealthTrackRow Track, EQualityIssueKind? Kind)> kinds, EQualityIssueKind kind)
    {
        return kinds.Where(pair => pair.Kind == kind).Select(pair => pair.Track).ToList();
    }

    private static LowQualityAlbum BuildRow(EQualityIssueKind kind, long? albumId, HealthAlbumRow? albumRow, List<HealthTrackRow> members, List<HealthTrackRow> affected)
    {
        var first = members[0];
        var isCompilation = albumRow is { ArtistId: null };
        var (artistId, artistName) = albumRow is not null
            ? (albumRow.ArtistId, albumRow.ArtistName)
            : MostFrequentArtist(members);

        var tracks = affected
            .OrderBy(track => track.TrackNumber ?? int.MaxValue)
            .ThenBy(track => track.Title, StringComparer.OrdinalIgnoreCase)
            .Select(track => new LowQualityTrack(track.Id, track.Title, track.MusicFile, Kbps(track.Bitrate)))
            .ToList();

        var lossless = kind == EQualityIssueKind.SuspectLossless;
        var maxKbps = members
            .Where(track => track.Bitrate > 0 && BestQualityPicker.IsLossless(track.MusicFile) == lossless)
            .Max(track => Kbps(track.Bitrate));

        return new LowQualityAlbum(
            kind,
            albumId,
            albumId.HasValue ? first.AlbumName : null,
            artistId,
            artistName,
            isCompilation,
            members.Count,
            tracks.Count,
            tracks.Min(track => track.Kbps),
            maxKbps,
            tracks);
    }

    private static (long? ArtistId, string? ArtistName) MostFrequentArtist(List<HealthTrackRow> members)
    {
        var track = members
            .Where(member => member.ArtistId.HasValue)
            .GroupBy(member => member.ArtistId)
            .OrderByDescending(group => group.Count())
            .Select(group => group.First())
            .FirstOrDefault();

        return (track?.ArtistId, track?.ArtistName);
    }
}