using Rok.Application.Features.LibraryHealth.Services;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RemoveMissingTracksRequestHandler(
    ITrackRepository trackRepository,
    ILibraryRepairRepository repairRepository,
    IFileSystem fileSystem) : IRequestHandler<RemoveMissingTracksRequest, Result<int>>
{
    public async Task<Result<int>> Handle(RemoveMissingTracksRequest request, CancellationToken cancellationToken)
    {
        var tracks = new List<TrackEntity>();

        foreach (long trackId in request.TrackIds.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();

            TrackEntity? track = await trackRepository.GetByIdAsync(trackId);

            if (track is not null && IsStillMissing(track.MusicFile))
            {
                tracks.Add(track);
            }
        }

        if (tracks.Count == 0)
        {
            return Result<int>.Ok(0);
        }

        int deleted = await trackRepository.DeleteTracksAsync([.. tracks.Select(track => track.Id)], cancellationToken: cancellationToken);

        await repairRepository.RefreshAfterTrackRemovalAsync(
            Owners(tracks, track => track.AlbumId),
            Owners(tracks, track => track.ArtistId),
            Owners(tracks, track => track.GenreId),
            cancellationToken);

        return Result<int>.Ok(deleted);
    }

    private bool IsStillMissing(string path)
    {
        return !string.IsNullOrWhiteSpace(path)
            && LibraryConsistencyChecker.IsReachable(path, fileSystem.DirectoryExists)
            && !fileSystem.FileExists(path);
    }

    private static long[] Owners(List<TrackEntity> tracks, Func<TrackEntity, long?> owner)
    {
        return [.. tracks.Select(owner).OfType<long>().Distinct()];
    }
}