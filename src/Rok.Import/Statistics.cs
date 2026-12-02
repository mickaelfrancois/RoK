using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Entities;

namespace Rok.Import;

public class Statistics(ITrackRepository trackRepository, IAlbumRepository albumRepository, IArtistRepository artistRepository, IGenreRepository genreRepository, ILogger<Statistics> logger)
{
    private IEnumerable<TrackEntity>? _tracks;
    private IEnumerable<AlbumEntity>? _albums;
    private IEnumerable<GenreEntity>? _genres;
    private IEnumerable<ArtistEntity>? _artists;


    /// <summary>Clears the cached repository snapshots; call once at the start of each statistics pass.</summary>
    public void Reset()
    {
        _tracks = null;
        _albums = null;
        _genres = null;
        _artists = null;
    }

    private async Task<IEnumerable<TrackEntity>> GetTracksCacheAsync()
    {
        _tracks ??= await trackRepository.GetAllAsync(RepositoryConnectionKind.Background);

        return _tracks;
    }

    private async Task<IEnumerable<AlbumEntity>> GetAlbumsCacheAsync()
    {
        _albums ??= await albumRepository.GetAllAsync(RepositoryConnectionKind.Background);

        return _albums;
    }

    private async Task<IEnumerable<GenreEntity>> GetGenresCacheAsync()
    {
        _genres ??= await genreRepository.GetAllAsync(RepositoryConnectionKind.Background);

        return _genres;
    }

    private async Task<IEnumerable<ArtistEntity>> GetArtistsCacheAsync()
    {
        _artists ??= await artistRepository.GetAllAsync(RepositoryConnectionKind.Background);

        return _artists;
    }


    private static Dictionary<long, T> ToDictionary<T>(IEnumerable<T> items, Func<T, long> idSelector)
    {
        Dictionary<long, T> result = [];

        foreach (T item in items)
            result.TryAdd(idSelector(item), item);

        return result;
    }


    public async Task UpdateAlbumsAsync(IEnumerable<long> albumsId, CancellationToken cancellationToken = default)
    {
        if (!albumsId.Any())
            return;

        ILookup<long?, TrackEntity> tracksByAlbum = (await GetTracksCacheAsync()).ToLookup(t => t.AlbumId);
        Dictionary<long, AlbumEntity> albumsById = ToDictionary(await GetAlbumsCacheAsync(), a => a.Id);

        foreach (long albumId in albumsId)
        {
            if (!albumsById.TryGetValue(albumId, out AlbumEntity? album))
                continue;

            List<TrackEntity> albumTracks = tracksByAlbum[albumId].ToList();

            if (album.TrackCount == albumTracks.Count && album.Duration == albumTracks.Sum(t => t.Duration))
                continue; // No changes needed

            // TODO: pass cancellationToken when repositories support it
            await albumRepository.UpdateStatisticsAsync(albumId, albumTracks.Count, albumTracks.Sum(t => t.Duration), RepositoryConnectionKind.Background);
        }
    }

    public async Task UpdateArtistsAsync(IEnumerable<long> artistsId, CancellationToken cancellationToken = default)
    {
        if (!artistsId.Any())
            return;

        ILookup<long?, TrackEntity> tracksByArtist = (await GetTracksCacheAsync()).ToLookup(t => t.ArtistId);
        ILookup<long?, AlbumEntity> albumsByArtist = (await GetAlbumsCacheAsync()).ToLookup(a => a.ArtistId);
        Dictionary<long, ArtistEntity> artistsById = ToDictionary(await GetArtistsCacheAsync(), a => a.Id);

        foreach (long artistId in artistsId)
        {
            try
            {
                if (!artistsById.TryGetValue(artistId, out ArtistEntity? artist))
                    continue;

                List<TrackEntity> albumTracks = tracksByArtist[artistId].ToList();
                List<AlbumEntity> artistAlbums = albumsByArtist[artistId].ToList();

                int trackCount = albumTracks.Count;
                long totalDurationSeconds = albumTracks.Sum(t => t.Duration);
                int albumCount = artistAlbums.Count(a => !a.IsCompilation && !a.IsLive && !a.IsBestOf);
                int bestofCount = artistAlbums.Count(a => a.IsBestOf && !a.IsCompilation);
                int liveCount = artistAlbums.Count(a => a.IsLive && !a.IsCompilation);
                int compilationCount = artistAlbums.Count(a => a.IsCompilation);

                List<AlbumEntity> albumYears = artistAlbums.Where(a => a.Year.HasValue && !a.IsCompilation && !a.IsLive && !a.IsBestOf).ToList();
                int? yearMini = albumYears.Count > 0 ? albumYears.Min(a => a.Year!.Value) : null;
                int? yearMaxi = albumYears.Count > 0 ? albumYears.Max(a => a.Year!.Value) : null;

                if (yearMini == 0)
                    yearMini = null;
                if (yearMaxi == 0)
                    yearMaxi = null;

                if (artist.TrackCount == trackCount &&
                   artist.TotalDurationSeconds == totalDurationSeconds &&
                   artist.AlbumCount == albumCount &&
                   artist.BestofCount == bestofCount &&
                   artist.LiveCount == liveCount &&
                   artist.CompilationCount == compilationCount &&
                   artist.YearMini == yearMini &&
                   artist.YearMaxi == yearMaxi)
                    continue; // No changes needed

                // TODO: pass cancellationToken when repositories support it
                await artistRepository.UpdateStatisticsAsync(
                    artistId,
                    trackCount,
                    totalDurationSeconds,
                    albumCount,
                    bestofCount,
                    liveCount,
                    compilationCount,
                    yearMini,
                    yearMaxi,
                    RepositoryConnectionKind.Background
                );
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to update statistics for artist {ArtistId}", artistId);
            }
        }
    }

    public async Task UpdateGenresAsync(IEnumerable<long> genresId, CancellationToken cancellationToken = default)
    {
        if (!genresId.Any())
            return;

        IEnumerable<TrackEntity> tracks = await GetTracksCacheAsync();
        ILookup<long?, TrackEntity> tracksByGenre = tracks.ToLookup(t => t.GenreId);
        ILookup<long?, AlbumEntity> albumsByGenre = (await GetAlbumsCacheAsync()).ToLookup(a => a.GenreId);
        ILookup<long?, ArtistEntity> artistsByGenre = (await GetArtistsCacheAsync()).ToLookup(a => a.GenreId);
        Dictionary<long, GenreEntity> genresById = ToDictionary(await GetGenresCacheAsync(), g => g.Id);

        HashSet<long?> artistIdsWithTracks = tracks.Select(t => t.ArtistId).ToHashSet();

        foreach (long genreId in genresId)
        {
            if (!genresById.TryGetValue(genreId, out GenreEntity? genre))
                continue;

            List<TrackEntity> genreTracks = tracksByGenre[genreId].ToList();
            List<AlbumEntity> genreAlbums = albumsByGenre[genreId].ToList();
            List<ArtistEntity> genreArtists = artistsByGenre[genreId].Where(a => artistIdsWithTracks.Contains(a.Id)).ToList();

            int trackCount = genreTracks.Count;
            int artistCount = genreArtists.Count;
            long totalDurationSeconds = genreTracks.Sum(t => t.Duration);
            int albumCount = genreAlbums.Count(a => !a.IsCompilation && !a.IsLive && !a.IsBestOf);
            int bestofCount = genreAlbums.Count(a => a.IsBestOf && !a.IsCompilation);
            int liveCount = genreAlbums.Count(a => a.IsLive && !a.IsCompilation);
            int compilationCount = genreAlbums.Count(a => a.IsCompilation);

            if (genre.TrackCount == trackCount &&
               genre.ArtistCount == artistCount &&
               genre.TotalDurationSeconds == totalDurationSeconds &&
               genre.AlbumCount == albumCount &&
               genre.BestofCount == bestofCount &&
               genre.LiveCount == liveCount &&
               genre.CompilationCount == compilationCount)
                continue; // No changes needed

            // TODO: pass cancellationToken when repositories support it
            await genreRepository.UpdateStatisticsAsync(
                genreId,
                trackCount,
                artistCount,
                albumCount,
                bestofCount,
                liveCount,
                compilationCount,
                totalDurationSeconds,
                RepositoryConnectionKind.Background
            );
        }
    }
}