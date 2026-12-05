using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Features.LibraryHealth.Services;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>Builds the library health report from read-only rows and picture file checks.</summary>
public sealed class GetLibraryHealthRequestHandler(
    ILibraryHealthRepository repository,
    IAlbumPicture albumPicture,
    IArtistPicture artistPicture,
    IFileSystem fileSystem,
    TimeProvider timeProvider) : IRequestHandler<GetLibraryHealthRequest, LibraryHealthReport>
{
    public async Task<LibraryHealthReport> Handle(GetLibraryHealthRequest request, CancellationToken cancellationToken)
    {
        var startedAt = timeProvider.GetTimestamp();

        var tracksTask = repository.GetTracksAsync(cancellationToken);
        var albumsTask = repository.GetAlbumsAsync(cancellationToken);
        var artistsTask = repository.GetArtistsAsync(cancellationToken);
        var playlistsTask = repository.GetPlaylistsWithMissingTracksAsync(cancellationToken);

        await Task.WhenAll(tracksTask, albumsTask, artistsTask, playlistsTask).ConfigureAwait(false);

        var tracks = await tracksTask.ConfigureAwait(false);
        var albums = await albumsTask.ConfigureAwait(false);
        var artists = await artistsTask.ConfigureAwait(false);
        var playlists = await playlistsTask.ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        var duplicates = DuplicateTrackGrouper.Group(tracks);
        var lowQualityAlbums = TrackQualityClassifier.FindAlbums(tracks, albums);

        cancellationToken.ThrowIfCancellationRequested();

        var nameGroups = await NameInBiographiesAsync(ArtistNameMatcher.Match(artists.Where(a => !string.IsNullOrWhiteSpace(a.Name))), cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        var incompleteTags = BuildIncompleteTags(tracks, albums);

        cancellationToken.ThrowIfCancellationRequested();

        var trackCountMismatches = LibraryConsistencyChecker.FindTrackCountMismatches(albums, tracks);
        var playlistsWithMissingTracks = playlists
            .Select(playlist => new PlaylistWithMissingTracks(playlist.PlaylistId, playlist.Name, playlist.MissingTrackCount))
            .OrderBy(playlist => playlist.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var (missingCovers, artistsWithoutPhoto, movedFolders, missingFiles) = await Task.Run(
            () =>
            {
                var moved = MovedAlbumFolderFinder.Find(albums, tracks, fileSystem.DirectoryExists);
                var movedIds = moved.Select(m => m.AlbumId).ToHashSet();
                var (covers, photos) = CheckPictures(albums.Where(a => !movedIds.Contains(a.Id)).ToList(), artists, cancellationToken);
                var files = LibraryConsistencyChecker.FindMissingFiles(tracks, fileSystem.FileExists, fileSystem.DirectoryExists, cancellationToken);

                return (covers, photos, moved, files);
            },
            cancellationToken).ConfigureAwait(false);

        return new LibraryHealthReport(
            timeProvider.GetUtcNow(),
            timeProvider.GetElapsedTime(startedAt),
            tracks.Count,
            albums.Count,
            duplicates,
            missingCovers,
            incompleteTags,
            artistsWithoutPhoto,
            nameGroups,
            movedFolders,
            trackCountMismatches,
            playlistsWithMissingTracks,
            missingFiles,
            lowQualityAlbums);
    }

    /// <summary>
    /// Names the artist whose spelling the biographies write, in the probable groups only: names one edit apart are often
    /// two different artists (Alestorm and Halestorm), and the badge would then push a wrong merge.
    /// </summary>
    private async Task<IReadOnlyList<ArtistNameGroup>> NameInBiographiesAsync(IReadOnlyList<ArtistNameGroup> groups, CancellationToken cancellationToken)
    {
        var probable = groups.Where(g => g.Match == EArtistNameMatch.Probable).ToList();

        if (probable.Count == 0)
        {
            return groups;
        }

        var ids = probable.SelectMany(g => g.Artists).Select(a => a.ArtistId).Distinct().ToList();
        var biographies = await repository.GetArtistBiographiesAsync(ids, cancellationToken).ConfigureAwait(false);

        return groups
            .Select(g => g.Match != EArtistNameMatch.Probable ? g : g with
            {
                BiographyNamedArtistId = ArtistBiographyNameRule.FindNamedArtist(
                    g.Artists.Select(a => new ArtistBiographyCandidate(a.ArtistId, a.Name, biographies.GetValueOrDefault(a.ArtistId))).ToList()),
            })
            .ToList();
    }

    private (List<MissingCoverAlbum> MissingCovers, List<ArtistWithoutPhoto> ArtistsWithoutPhoto) CheckPictures(
        IReadOnlyList<HealthAlbumRow> albums,
        IReadOnlyList<HealthArtistRow> artists,
        CancellationToken cancellationToken)
    {
        var missingCovers = new List<MissingCoverAlbum>();

        foreach (var album in albums)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(album.AlbumPath) || albumPicture.PictureFileExists(album.AlbumPath))
            {
                continue;
            }

            missingCovers.Add(new MissingCoverAlbum(album.Id, album.Name, album.AlbumPath, album.ArtistId, album.ArtistName));
        }

        var withoutPhoto = new List<ArtistWithoutPhoto>();

        foreach (var artist in artists)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (artist.AlbumCount <= 0 || string.IsNullOrWhiteSpace(artist.Name) || artistPicture.PictureFileExists(artist.Name))
            {
                continue;
            }

            withoutPhoto.Add(new ArtistWithoutPhoto(artist.Id, artist.Name, artist.AlbumCount));
        }

        missingCovers.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        withoutPhoto.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

        return (missingCovers, withoutPhoto);
    }

    private static List<IncompleteTagItem> BuildIncompleteTags(
        IReadOnlyList<HealthTrackRow> tracks,
        IReadOnlyList<HealthAlbumRow> albums)
    {
        var items = new List<IncompleteTagItem>();

        foreach (var track in tracks)
        {
            if (track.TrackNumber is null or <= 0)
            {
                items.Add(TrackItem(EIncompleteTagKind.MissingTrackNumber, track));
            }

            if (track.GenreId is null or <= 0)
            {
                items.Add(TrackItem(EIncompleteTagKind.MissingGenre, track));
            }
        }

        foreach (var album in albums)
        {
            if (album.Year is null or <= 0)
            {
                items.Add(AlbumItem(EIncompleteTagKind.MissingAlbumYear, album));
            }

            if (album.GenreId is null or <= 0)
            {
                items.Add(AlbumItem(EIncompleteTagKind.MissingGenre, album));
            }
        }

        return items;
    }

    private static IncompleteTagItem TrackItem(EIncompleteTagKind kind, HealthTrackRow track)
    {
        return new IncompleteTagItem(kind, false, track.Id, track.Title, track.AlbumId, track.AlbumName, track.ArtistName, track.MusicFile);
    }

    private static IncompleteTagItem AlbumItem(EIncompleteTagKind kind, HealthAlbumRow album)
    {
        return new IncompleteTagItem(kind, true, null, null, album.Id, album.Name, album.ArtistName, album.AlbumPath);
    }
}