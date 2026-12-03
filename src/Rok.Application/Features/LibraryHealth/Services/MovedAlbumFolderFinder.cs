using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>Finds the albums whose stored folder holds none of their tracks, and the folder their tracks are in now.</summary>
public static class MovedAlbumFolderFinder
{
    /// <summary>Finds the albums whose folder no longer matches their tracks.</summary>
    /// <param name="albums">Every album.</param>
    /// <param name="tracks">Every track.</param>
    /// <param name="directoryExists">Tells whether a folder exists on disk.</param>
    /// <returns>One entry per album with a stale folder, sorted by album name.</returns>
    public static List<MovedAlbumFolder> Find(IReadOnlyList<HealthAlbumRow> albums, IReadOnlyList<HealthTrackRow> tracks, Func<string, bool> directoryExists)
    {
        var foldersByAlbum = new Dictionary<long, HashSet<string>>();

        foreach (var track in tracks)
        {
            if (track.AlbumId is not { } albumId || string.IsNullOrWhiteSpace(track.MusicFile))
            {
                continue;
            }

            var folder = Path.GetDirectoryName(track.MusicFile);

            if (string.IsNullOrEmpty(folder))
            {
                continue;
            }

            if (!foldersByAlbum.TryGetValue(albumId, out var folders))
            {
                folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foldersByAlbum[albumId] = folders;
            }

            folders.Add(TrimSeparators(folder));
        }

        var moved = new List<MovedAlbumFolder>();

        foreach (var album in albums)
        {
            if (!foldersByAlbum.TryGetValue(album.Id, out var folders) || folders.Count == 0)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(album.AlbumPath) && folders.Any(folder => IsSameOrInside(folder, album.AlbumPath)))
            {
                continue;
            }

            var newFolder = folders.Count == 1 && directoryExists(folders.First()) ? folders.First() : null;

            moved.Add(new MovedAlbumFolder(album.Id, album.Name, album.ArtistName, album.AlbumPath, newFolder));
        }

        moved.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

        return moved;
    }

    /// <summary>Tells whether a folder is the album folder or one of its sub-folders, as the discs of an album are.</summary>
    /// <param name="folder">The folder of a track.</param>
    /// <param name="albumPath">The stored folder of the album.</param>
    /// <returns><see langword="true"/> when the track belongs under the album folder.</returns>
    public static bool IsSameOrInside(string folder, string albumPath)
    {
        var root = TrimSeparators(albumPath);
        var candidate = TrimSeparators(folder);

        if (string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return candidate.Length > root.Length
            && candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            && (candidate[root.Length] == Path.DirectorySeparatorChar || candidate[root.Length] == Path.AltDirectorySeparatorChar);
    }

    private static string TrimSeparators(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}