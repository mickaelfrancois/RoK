using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Infrastructure.Repositories;

public class PlaylistTrackRepository(IDbConnection connection, [FromKeyedServices("BackgroundConnection")] IDbConnection backgroundConnection, ILogger<PlaylistTrackRepository> logger, TimeProvider timeProvider) : GenericRepository<PlaylistTrackRepository>(connection, backgroundConnection, null, logger, timeProvider), IPlaylistTrackRepository
{
    private const string AddSql = "INSERT INTO playlisttracks (playlistid, trackid, position, listened, creatdate) VALUES (@playlistId, @trackId, @position, @listened, @creatdate)";
    private const string AppendSql = "INSERT INTO playlisttracks (playlistid, trackid, position, listened, creatdate) SELECT @playlistId, @trackId, COALESCE(MAX(position) + 1, 0), 0, @creatdate FROM playlisttracks WHERE playlistid = @playlistId";
    private const string DeleteSql = "DELETE FROM playlisttracks WHERE playlistid = @playlistId";
    private const string DeleteTrackSql = "DELETE FROM playlisttracks WHERE playlistid = @playlistId AND trackid = @trackId";
    private const string SelectSql = "SELECT id FROM playlisttracks WHERE playlistid = @playlistId AND trackid = @trackId";
    private const string SelectTracksSql = "SELECT * FROM playlisttracks WHERE playlistid = @playlistId";
    private const string UpdatePositionSql = "UPDATE playlisttracks SET position = @position WHERE id = @id";

    public async Task<long> AddAsync(PlaylistTrackEntity entity, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return await localConnection.ExecuteAsync(AddSql, new { playlistId = entity.PlaylistId, trackId = entity.TrackId, position = entity.Position, listened = entity.Listened, creatdate = _timeProvider.GetUtcNow().UtcDateTime });
    }

    public async Task<long> AppendAsync(long playlistId, long trackId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return await localConnection.ExecuteAsync(AppendSql, new { playlistId, trackId, creatdate = _timeProvider.GetUtcNow().UtcDateTime });
    }

    public async Task<long> DeleteAsync(long playlistId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return await localConnection.ExecuteAsync(DeleteSql, new { playlistId });
    }

    public async Task<long> DeleteAsync(long playlistId, long trackId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return await localConnection.ExecuteAsync(DeleteTrackSql, new { playlistId, trackId });
    }

    public async Task<long> GetAsync(long playlistId, long trackId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return await localConnection.ExecuteScalarAsync<int>(SelectSql, new { playlistId, trackId });
    }

    public Task<IEnumerable<PlaylistTrackEntity>> GetAsync(long playlistId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return localConnection.QueryAsync<PlaylistTrackEntity>(SelectTracksSql, new { playlistId });
    }

    public async Task<long> UpdatePositionAsync(long id, int position, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        return await localConnection.ExecuteAsync(UpdatePositionSql, new { id, position });
    }
}