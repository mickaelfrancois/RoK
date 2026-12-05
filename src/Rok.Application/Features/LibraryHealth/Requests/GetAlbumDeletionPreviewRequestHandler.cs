using Rok.Application.Features.LibraryHealth.Deletion;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class GetAlbumDeletionPreviewRequestHandler(
    IAlbumRepository albumRepository,
    ITrackRepository trackRepository,
    ILibraryRepairRepository repairRepository,
    AlbumDeletionPlanBuilder planBuilder) : IRequestHandler<GetAlbumDeletionPreviewRequest, Result<AlbumDeletionPreview>>
{
    public async Task<Result<AlbumDeletionPreview>> Handle(GetAlbumDeletionPreviewRequest request, CancellationToken cancellationToken)
    {
        var album = await albumRepository.GetByIdAsync(request.AlbumId);

        if (album is null)
        {
            return Result<AlbumDeletionPreview>.Fail(new NotFoundError("album.not_found", $"Album {request.AlbumId} was not found."));
        }

        var tracks = (await trackRepository.GetByAlbumIdAsync(request.AlbumId)).ToList();

        var playbackError = planBuilder.CheckNotInPlayback(request.AlbumId);

        if (playbackError is not null)
        {
            return Result<AlbumDeletionPreview>.Fail(playbackError);
        }

        var plan = await planBuilder.BuildAsync(tracks, cancellationToken);
        var volumeError = planBuilder.CheckRecyclable(plan);

        if (volumeError is not null)
        {
            return Result<AlbumDeletionPreview>.Fail(volumeError);
        }

        var planned = tracks.Where(track => plan.TrackIds.Contains(track.Id)).ToList();
        var playlistCount = await repairRepository.CountPlaylistsOfTracksAsync(plan.TrackIds.ToList(), cancellationToken);

        return Result<AlbumDeletionPreview>.Ok(new AlbumDeletionPreview(
            album.Id,
            album.Name,
            plan,
            planned.Sum(track => track.ListenCount),
            planned.Count(track => track.Score > 0),
            playlistCount));
    }
}