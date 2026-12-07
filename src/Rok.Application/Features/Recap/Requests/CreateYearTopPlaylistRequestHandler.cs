using System.Data;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces.Repositories;
using Rok.Shared.Enums;

namespace Rok.Application.Features.Recap.Requests;

/// <summary>
/// Creates the "Top year" playlist. Keeps only the tracks of the top that still exist, in the order of the top.
/// The header (with its track count and duration) and the track links are written in one transaction, so a failure leaves no playlist.
/// </summary>
public sealed class CreateYearTopPlaylistRequestHandler(
    IMediator mediator,
    ITrackRepository tracks,
    IPlaylistHeaderRepository headers,
    IPlaylistTrackRepository playlistTracks,
    IDbConnection connection,
    TimeProvider timeProvider,
    ILogger<CreateYearTopPlaylistRequestHandler> logger) : IRequestHandler<CreateYearTopPlaylistRequest, Result<long>>
{
    public async Task<Result<long>> Handle(CreateYearTopPlaylistRequest request, CancellationToken cancellationToken)
    {
        Result<YearRecapDto> recap = await mediator.Send(new GetYearRecapRequest(request.Year), cancellationToken);
        if (!recap.IsSuccess)
            return Result<long>.Fail(recap.Errors);

        List<TrackEntity> existing = [];

        foreach (long trackId in recap.Value.TopTrackIds)
        {
            TrackEntity? track = await tracks.GetByIdAsync(trackId);
            if (track is not null) existing.Add(track);
        }

        if (existing.Count == 0)
            return Result<long>.Fail(new NotFoundError("recap.playlist_empty", $"No track of the {request.Year} top exists anymore."));

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        PlaylistHeaderEntity header = new()
        {
            Name = request.Name.Trim(),
            Type = (int)PlaylistType.Classic,
            TrackMaximum = 100,
            DurationMaximum = 120,
            TrackCount = existing.Count,
            Duration = existing.Sum(t => t.Duration),
            CreatDate = now,
            EditDate = now
        };

        if (connection.State != ConnectionState.Open)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            long playlistId = await headers.AddAsync(header);
            if (playlistId <= 0)
            {
                transaction.Rollback();
                return Result<long>.Fail(new OperationError("playlist.create_failed", "Failed to create playlist."));
            }

            for (int position = 0; position < existing.Count; position++)
            {
                await playlistTracks.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = existing[position].Id, Position = position });
            }

            transaction.Commit();

            return Result<long>.Ok(playlistId);
        }
        catch (Exception ex)
        {
            transaction.Rollback();
            logger.LogError(ex, "Failed to create the top playlist of {Year}.", request.Year);

            return Result<long>.Fail(new OperationError("recap.playlist_failed", "Failed to create the top playlist due to an error."));
        }
    }
}