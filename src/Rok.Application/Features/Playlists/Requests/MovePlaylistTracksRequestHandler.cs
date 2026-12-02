using System.Data;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Playlists.Requests;

public class MovePlaylistTracksRequest : IRequest<Result<bool>>
{
    public long PlaylistId { get; set; }

    public List<long> Tracks { get; set; } = [];
}


public class MovePlaylistTracksRequestHandler(IPlaylistTrackRepository _repository, IDbConnection _connection, ILogger<MovePlaylistTracksRequestHandler> _logger) : IRequestHandler<MovePlaylistTracksRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(MovePlaylistTracksRequest message, CancellationToken cancellationToken)
    {
        if (_connection.State != ConnectionState.Open)
            _connection.Open();

        using IDbTransaction transaction = _connection.BeginTransaction();

        try
        {
            IEnumerable<PlaylistTrackEntity> currentTracksEnumerable = await _repository.GetAsync(message.PlaylistId);
            List<PlaylistTrackEntity> currentTracks = currentTracksEnumerable.ToList();

            Dictionary<long, PlaylistTrackEntity> byTrackId = currentTracks
                .GroupBy(t => t.TrackId)
                .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Position).ThenBy(t => t.Id).First());

            for (int newIndex = 0; newIndex < message.Tracks.Count; newIndex++)
            {
                long trackId = message.Tracks[newIndex];

                if (!byTrackId.TryGetValue(trackId, out PlaylistTrackEntity? playlistTrack))
                    continue;

                if (playlistTrack.Position == newIndex)
                    continue;

                long rowsAffected = await _repository.UpdatePositionAsync(playlistTrack.Id, newIndex, RepositoryConnectionKind.Foreground);
                if (rowsAffected <= 0)
                    throw new InvalidOperationException("Failed to update track position in playlist.");
            }

            transaction.Commit();
        }
        catch (Exception ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to move tracks in playlist {PlaylistId}.", message.PlaylistId);
            return Result<bool>.Fail(new OperationError("playlist.move_tracks_failed", "Failed to move tracks in playlist due to an error."));
        }

        return Result<bool>.Ok(true);
    }
}