using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>Compares the library database with its tracks and with the files on disk.</summary>
public static class LibraryConsistencyChecker
{
    /// <summary>Finds the albums whose stored track count differs from the number of their tracks.</summary>
    /// <param name="albums">Every album.</param>
    /// <param name="tracks">Every track.</param>
    /// <returns>One entry per album with a wrong count, sorted by album name.</returns>
    public static List<AlbumTrackCountMismatch> FindTrackCountMismatches(IReadOnlyList<HealthAlbumRow> albums, IReadOnlyList<HealthTrackRow> tracks)
    {
        var counts = new Dictionary<long, int>();

        foreach (var track in tracks)
        {
            if (track.AlbumId is { } albumId)
            {
                counts[albumId] = counts.GetValueOrDefault(albumId) + 1;
            }
        }

        var mismatches = albums
            .Select(album => (Album: album, Actual: counts.GetValueOrDefault(album.Id)))
            .Where(pair => pair.Album.TrackCount != pair.Actual)
            .Select(pair => new AlbumTrackCountMismatch(pair.Album.Id, pair.Album.Name, pair.Album.ArtistName, pair.Album.AlbumPath, pair.Album.TrackCount, pair.Actual))
            .ToList();

        mismatches.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

        return mismatches;
    }

    /// <summary>
    /// Finds the tracks whose file is gone. A track is only reported when the top folder of its path is reachable, so
    /// an unplugged drive, an offline share or a renamed library folder never reports every track as missing.
    /// </summary>
    /// <param name="tracks">Every track.</param>
    /// <param name="fileExists">Tells whether a file exists on disk.</param>
    /// <param name="directoryExists">Tells whether a folder exists on disk.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>One entry per missing file, sorted by path.</returns>
    public static List<MissingTrackFile> FindMissingFiles(
        IReadOnlyList<HealthTrackRow> tracks,
        Func<string, bool> fileExists,
        Func<string, bool> directoryExists,
        CancellationToken cancellationToken = default)
    {
        var reachable = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<MissingTrackFile>();

        foreach (var track in tracks)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(track.MusicFile) || !IsReachable(track.MusicFile, directoryExists, reachable) || fileExists(track.MusicFile))
            {
                continue;
            }

            missing.Add(new MissingTrackFile(track.Id, track.Title, track.ArtistName, track.AlbumId, track.AlbumName, track.MusicFile));
        }

        missing.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path));

        return missing;
    }

    /// <summary>Tells whether the top folder of a file path exists, for example <c>D:\Music</c> for <c>D:\Music\Artist\01.mp3</c>.</summary>
    /// <param name="path">The path of a file.</param>
    /// <param name="directoryExists">Tells whether a folder exists on disk.</param>
    /// <returns><see langword="true"/> when the top folder exists.</returns>
    public static bool IsReachable(string path, Func<string, bool> directoryExists)
    {
        var anchor = GetAnchor(path);

        return anchor is not null && directoryExists(anchor);
    }

    private static bool IsReachable(string path, Func<string, bool> directoryExists, Dictionary<string, bool> cache)
    {
        var anchor = GetAnchor(path);

        if (anchor is null)
        {
            return false;
        }

        if (!cache.TryGetValue(anchor, out var exists))
        {
            exists = directoryExists(anchor);
            cache[anchor] = exists;
        }

        return exists;
    }

    private static string? GetAnchor(string path)
    {
        var root = Path.GetPathRoot(path);

        if (string.IsNullOrEmpty(root))
        {
            return null;
        }

        var rest = path[root.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var separator = rest.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

        return separator <= 0 ? root : Path.Combine(root, rest[..separator]);
    }
}