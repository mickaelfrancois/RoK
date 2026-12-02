using System.Data;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Playlists.Requests;

public class CreatePlaylistTracksRequest : IRequest<Unit>
{
    public long PlaylistId { get; set; }

    public List<CreatePlaylistTracksDto> Tracks { get; set; } = [];
}


public class CreatePlaylistTracksRequestHandler(IPlaylistTrackRepository _repository, IDbConnection _connection) : IRequestHandler<CreatePlaylistTracksRequest, Unit>
{
    public async Task<Unit> Handle(CreatePlaylistTracksRequest request, CancellationToken cancellationToken)
    {
        if (_connection.State != ConnectionState.Open)
            _connection.Open();

        using IDbTransaction transaction = _connection.BeginTransaction();

        try
        {
            await _repository.DeleteAsync(request.PlaylistId);

            foreach (CreatePlaylistTracksDto track in request.Tracks)
            {
                PlaylistTrackEntity trackEntity = new()
                {
                    PlaylistId = request.PlaylistId,
                    TrackId = track.TrackId,
                    Position = track.Position,
                    Listened = track.Listened
                };
                await _repository.AddAsync(trackEntity);
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }

        return Unit.Value;
    }
}