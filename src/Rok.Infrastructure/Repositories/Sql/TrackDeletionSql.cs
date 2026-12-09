namespace Rok.Infrastructure.Repositories.Sql;

/// <summary>
/// Deletes tracks inside an open transaction: their playlist entries first, then the rows, then the counters of the playlists
/// they left. Listening events and the other rows tied to a track go with it through the foreign keys.
/// </summary>
internal static class TrackDeletionSql
{
    private const string SelectPlaylistsOfTracksSql = "SELECT DISTINCT playlistId FROM playlistTracks WHERE trackId IN @ids";
    private const string DeletePlaylistTracksOfTracksSql = "DELETE FROM playlistTracks WHERE trackId IN @ids";
    private const string DeleteTracksSql = "DELETE FROM tracks WHERE id IN @ids";
    private const int ChunkSize = 500;

    /// <summary>Deletes <paramref name="trackIds"/> in chunks.</summary>
    /// <returns>The number of track rows deleted.</returns>
    public static async Task<int> DeleteAsync(IDbConnection connection, IReadOnlyCollection<long> trackIds, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        int deleted = 0;
        HashSet<long> playlistIds = [];

        foreach (long[] chunk in trackIds.Chunk(ChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();

            playlistIds.UnionWith(await connection.QueryAsync<long>(SelectPlaylistsOfTracksSql, new { ids = chunk }, transaction));
            await connection.ExecuteAsync(DeletePlaylistTracksOfTracksSql, new { ids = chunk }, transaction);
            deleted += await connection.ExecuteAsync(DeleteTracksSql, new { ids = chunk }, transaction);
        }

        foreach (long[] chunk in playlistIds.Chunk(ChunkSize))
        {
            await connection.ExecuteAsync(LibraryCounterSql.RefreshPlaylistsSql, new { ids = chunk }, transaction);
        }

        return deleted;
    }
}