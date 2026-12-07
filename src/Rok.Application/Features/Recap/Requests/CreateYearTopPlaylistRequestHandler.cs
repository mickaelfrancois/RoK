using System.Data;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces.Repositories;
using Rok.Shared.Enums;

namespace Rok.Application.Features.Recap.Requests;

/// <summary>
/// Creates the "Top year" playlist, or refreshes the classic playlist of the same name. Keeps only the tracks of the top that still exist, in the order of the top.
/// The header (with its track count and duration) and the track links are written in one transaction, so a failure leaves no half-written playlist.
/// </summary>
public sealed class CreateYearTopPlaylistRequestHandler(
    IMediator mediator,
    ITrackRepository tracks,
    IPlaylistHeaderRepository headers,
    IPlaylistTrackRepository playlistTracks,
    IDbConnection connection,
    TimeProvider timeProvider,
    ILogger<CreateYearTopPlaylistRequestHandler> logger) : IRequestHandler<CreateYearTopPlaylistRequest, Result<YearTopPlaylistResult>>
{
    public async Task<Result<YearTopPlaylistResult>> Handle(CreateYearTopPlaylistRequest request, CancellationToken cancellationToken)
    {
        Result<YearRecapDto> recap = await mediator.Send(new GetYearRecapRequest(request.Year), cancellationToken);
        if (!recap.IsSuccess)
            return Result<YearTopPlaylistResult>.Fail(recap.Errors);

        List<TrackEntity> existing = [];

        foreach (long trackId in recap.Value.TopTrackIds)
        {
            TrackEntity? track = await tracks.GetByIdAsync(trackId);
            if (track is not null) existing.Add(track);
        }

        if (existing.Count == 0)
            return Result<YearTopPlaylistResult>.Fail(new NotFoundError("recap.playlist_empty", $"No track of the {request.Year} top exists anymore."));

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        string name = request.Name.Trim();
        PlaylistHeaderEntity? current = (await headers.GetAllAsync())
            .FirstOrDefault(h => h.Type == (int)PlaylistType.Classic && string.Equals(h.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        bool update = current is not null;
        PlaylistHeaderEntity header = current ?? new PlaylistHeaderEntity
        {
            Name = name,
            Type = (int)PlaylistType.Classic,
            TrackMaximum = 100,
            DurationMaximum = 120,
            CreatDate = now
        };

        header.TrackCount = existing.Count;
        header.Duration = existing.Sum(t => t.Duration);
        header.EditDate = now;

        if (connection.State != ConnectionState.Open)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            long playlistId = header.Id;

            if (update)
            {
                if (!await headers.UpdateAsync(header))
                {
                    transaction.Rollback();
                    return Result<YearTopPlaylistResult>.Fail(new OperationError("playlist.update_failed", "Failed to update playlist."));
                }

                await playlistTracks.DeleteAsync(playlistId);
            }
            else
            {
                playlistId = await headers.AddAsync(header);
                if (playlistId <= 0)
                {
                    transaction.Rollback();
                    return Result<YearTopPlaylistResult>.Fail(new OperationError("playlist.create_failed", "Failed to create playlist."));
                }
            }

            for (int position = 0; position < existing.Count; position++)
            {
                await playlistTracks.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = existing[position].Id, Position = position });
            }

            transaction.Commit();

            return Result<YearTopPlaylistResult>.Ok(new YearTopPlaylistResult(playlistId, update));
        }
        catch (Exception ex)
        {
            transaction.Rollback();
            logger.LogError(ex, "Failed to write the top playlist of {Year}.", request.Year);

            return Result<YearTopPlaylistResult>.Fail(new OperationError("recap.playlist_failed", "Failed to create the top playlist due to an error."));
        }
    }
}