using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Entities;

namespace Rok.Import;

public class CleanLibraryService(ITrackRepository _trackRepository, IArtistRepository _artistRepository, IAlbumRepository _albumRepository, IGenreRepository _genreRepository, ILogger<CleanLibraryService> _logger) : ICleanLibrary
{
    public async Task<CleanLibraryResult> CleanAsync(IEnumerable<long> trackIDReaded, ImportStatisticsDto statistics, CancellationToken cancellationToken)
    {
        (int deleted, CleanLibraryResult result) = await RemoveTracksNotInLibraryAsync(trackIDReaded, cancellationToken);

        statistics.TracksDeleted += deleted;
        statistics.AlbumsDeleted += await CleanAlbumsWithoutTrackAsync();
        statistics.ArtistsDeleted += await CleanArtistsWithoutTrackAsync();
        statistics.GenresDeleted += await CleanGenresWithoutTrackAsync();

        return result;
    }

    private async Task<(int Deleted, CleanLibraryResult Result)> RemoveTracksNotInLibraryAsync(IEnumerable<long> trackIDReaded, CancellationToken cancellationToken)
    {
        int count;

        Stopwatch stopwatch = Stopwatch.StartNew();

        IEnumerable<TrackEntity> tracks = await _trackRepository.GetAllAsync(RepositoryConnectionKind.Background);

        HashSet<long> trackIDReadedSet = new(trackIDReaded);
        List<TrackEntity> tracksToDelete = tracks
            .Where(track => !trackIDReadedSet.Contains(track.Id))
            .ToList();

        if (tracksToDelete.Count == 0)
            return (0, CleanLibraryResult.Empty);

        try
        {
            count = await _trackRepository.DeleteTracksAsync(tracksToDelete.Select(track => track.Id).ToList(), RepositoryConnectionKind.Background, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Track cleaning was cancelled: {Message}", ex.Message);
            return (0, CleanLibraryResult.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while cleaning tracks without file.");
            return (0, CleanLibraryResult.Empty);
        }

        stopwatch.Stop();

        if (count > 0)
            _logger.LogInformation("{Count} tracks were deleted from database in {ElapsedMilliseconds} ms", count, stopwatch.ElapsedMilliseconds);

        CleanLibraryResult result = new(
            tracksToDelete.Where(track => track.AlbumId.HasValue).Select(track => track.AlbumId!.Value).Distinct().ToList(),
            tracksToDelete.Where(track => track.ArtistId.HasValue).Select(track => track.ArtistId!.Value).Distinct().ToList(),
            tracksToDelete.Where(track => track.GenreId.HasValue).Select(track => track.GenreId!.Value).Distinct().ToList());

        return (count, result);
    }

    private async Task<int> CleanAlbumsWithoutTrackAsync()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        int count = await _albumRepository.DeleteOrphansAsync(RepositoryConnectionKind.Background);

        if (count > 0)
            _logger.LogTrace("{Count} albums without track were deleted from database in {ElapsedMilliseconds} ms", count, stopwatch.ElapsedMilliseconds);

        return count;
    }

    private async Task<int> CleanArtistsWithoutTrackAsync()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        int count = await _artistRepository.DeleteOrphansAsync(RepositoryConnectionKind.Background);

        if (count > 0)
            _logger.LogTrace("{Count} artists without track were deleted from database in {ElapsedMilliseconds} ms", count, stopwatch.ElapsedMilliseconds);

        return count;
    }

    private async Task<int> CleanGenresWithoutTrackAsync()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        int count = await _genreRepository.DeleteOrphansAsync(RepositoryConnectionKind.Background);

        if (count > 0)
            _logger.LogTrace("{Count} genres without track were deleted from database in {ElapsedMilliseconds} ms", count, stopwatch.ElapsedMilliseconds);

        return count;
    }
}