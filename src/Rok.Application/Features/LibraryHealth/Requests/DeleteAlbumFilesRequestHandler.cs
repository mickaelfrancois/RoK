using Rok.Application.Features.LibraryHealth.Deletion;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class DeleteAlbumFilesRequestHandler(
    IAlbumRepository albumRepository,
    ITrackRepository trackRepository,
    ILibraryRepairRepository repairRepository,
    IFileSystem fileSystem,
    IRecycleBin recycleBin,
    AlbumDeletionPlanBuilder planBuilder) : IRequestHandler<DeleteAlbumFilesRequest, Result<AlbumDeletionOutcome>>
{
    public async Task<Result<AlbumDeletionOutcome>> Handle(DeleteAlbumFilesRequest request, CancellationToken cancellationToken)
    {
        var album = await albumRepository.GetByIdAsync(request.AlbumId);

        if (album is null)
        {
            return Result<AlbumDeletionOutcome>.Fail(new NotFoundError("album.not_found", $"Album {request.AlbumId} was not found."));
        }

        var playbackError = planBuilder.CheckNotInPlayback(request.AlbumId);

        if (playbackError is not null)
        {
            return Result<AlbumDeletionOutcome>.Fail(playbackError);
        }

        var tracks = (await trackRepository.GetByAlbumIdAsync(request.AlbumId)).ToList();
        var plan = await planBuilder.BuildAsync(tracks, cancellationToken);
        var volumeError = planBuilder.CheckRecyclable(plan);

        if (volumeError is not null)
        {
            return Result<AlbumDeletionOutcome>.Fail(volumeError);
        }

        if (!SameTargets(plan.Targets, request.ConfirmedTargets))
        {
            return Result<AlbumDeletionOutcome>.Fail(new ConflictError("album.delete.plan_changed", $"The files of album {request.AlbumId} changed since the confirmation."));
        }

        // Once a target may have left the disk, the database must follow whatever happens next:
        // cancellation is no longer honored and a failing target does not skip the disk check.
        var started = false;

        foreach (var target in plan.Targets)
        {
            try
            {
                await recycleBin.SendToRecycleBinAsync(target.Path, started ? CancellationToken.None : cancellationToken);

                started = true;
            }
            catch (OperationCanceledException) when (!started)
            {
                throw;
            }
            catch (Exception)
            {
                started = true;
            }
        }

        var databaseToken = started ? CancellationToken.None : cancellationToken;
        var planned = tracks.Where(track => plan.TrackIds.Contains(track.Id)).ToList();
        var gone = planned.Where(track => !fileSystem.FileExists(track.MusicFile)).ToList();
        var failedFiles = planned.Where(track => fileSystem.FileExists(track.MusicFile)).Select(track => track.MusicFile).ToList();

        if (gone.Count > 0)
        {
            await trackRepository.DeleteTracksAsync([.. gone.Select(track => track.Id)], cancellationToken: databaseToken);

            await repairRepository.RefreshAfterTrackRemovalAsync(
                Owners(gone, track => track.AlbumId),
                Owners(gone, track => track.ArtistId),
                Owners(gone, track => track.GenreId),
                databaseToken);
        }

        var albumRemoved = await albumRepository.GetByIdAsync(request.AlbumId) is null;

        return Result<AlbumDeletionOutcome>.Ok(new AlbumDeletionOutcome(gone.Count, albumRemoved, failedFiles));
    }

    private static bool SameTargets(IReadOnlyList<DeletionTarget> recomputed, IReadOnlyList<DeletionTarget> confirmed)
    {
        var left = recomputed.Select(Key).Order(StringComparer.Ordinal);
        var right = confirmed.Select(Key).Order(StringComparer.Ordinal);

        return left.SequenceEqual(right, StringComparer.Ordinal);
    }

    private static string Key(DeletionTarget target)
    {
        return $"{target.Kind}|{target.Path.ToUpperInvariant()}";
    }

    private static long[] Owners(List<TrackEntity> tracks, Func<TrackEntity, long?> owner)
    {
        return [.. tracks.Select(owner).OfType<long>().Distinct()];
    }
}