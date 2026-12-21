using Microsoft.Extensions.Logging;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.Repositories;

public class GenreMergeRepository(IDbConnection connection, IPendingTagWriteRepository pendingTagWrites, ILogger<GenreMergeRepository> logger) : IGenreMergeRepository
{
    private const string UpdateTargetSql = """
        UPDATE genres SET
            isFavorite = MAX(isFavorite, (SELECT isFavorite FROM genres WHERE id = @sourceId)),
            listenCount = listenCount + (SELECT listenCount FROM genres WHERE id = @sourceId),
            lastListen = (SELECT MAX(lastListen) FROM genres WHERE id IN (@targetId, @sourceId))
        WHERE id = @targetId
        """;

    private const string MoveTracksSql = "UPDATE tracks SET genreId = @targetId WHERE genreId = @sourceId";
    private const string MoveAlbumsSql = "UPDATE albums SET genreId = @targetId WHERE genreId = @sourceId";
    private const string MoveArtistsSql = "UPDATE artists SET genreId = @targetId WHERE genreId = @sourceId";
    private const string MoveEventsSql = "UPDATE ListeningEvents SET genreId = @targetId WHERE genreId = @sourceId";
    private const string CountPresetsSql = "SELECT COUNT(*) FROM EqualizerPreset WHERE Scope = @scope AND ScopeId = @scopeId";
    private const string DeletePresetSql = "DELETE FROM EqualizerPreset WHERE Scope = @scope AND ScopeId = @scopeId";
    private const string MovePresetSql = "UPDATE EqualizerPreset SET ScopeId = @scopeId WHERE Scope = @scope AND ScopeId = @fromId";
    private const string UpdatePlaylistCriteriaSql = "UPDATE playlists SET groupsJson = @groupsJson WHERE id = @playlistId";
    private const string DeleteSourceSql = "DELETE FROM genres WHERE id = @sourceId";

    public async Task ApplyAsync(GenreMergeDbChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(change.Criteria);
        ArgumentNullException.ThrowIfNull(change.PendingWrites);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(change.SourceId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(change.TargetId);

        if (change.SourceId == change.TargetId)
            throw new ArgumentException("Source and target must be different genres.", nameof(change));

        if (connection.State == ConnectionState.Closed)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            await ApplyInTransactionAsync(change, transaction, cancellationToken);

            transaction.Commit();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Merge of genre {SourceId} into {TargetId} failed, rolling back", change.SourceId, change.TargetId);
            transaction.Rollback();
            throw;
        }
    }

    private async Task ApplyInTransactionAsync(GenreMergeDbChange change, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        long sourceId = change.SourceId;
        long targetId = change.TargetId;

        int updated = await ExecuteAsync(UpdateTargetSql, new { targetId, sourceId }, transaction, cancellationToken);

        if (updated != 1)
            throw new InvalidOperationException($"Genre {targetId} not found.");

        await ExecuteAsync(MoveTracksSql, new { targetId, sourceId }, transaction, cancellationToken);
        await ExecuteAsync(MoveAlbumsSql, new { targetId, sourceId }, transaction, cancellationToken);
        await ExecuteAsync(MoveArtistsSql, new { targetId, sourceId }, transaction, cancellationToken);
        await ExecuteAsync(MoveEventsSql, new { targetId, sourceId }, transaction, cancellationToken);

        await MoveGenrePresetAsync(sourceId, targetId, transaction, cancellationToken);

        foreach (PlaylistCriteriaChange criteria in change.Criteria)
        {
            await ExecuteAsync(UpdatePlaylistCriteriaSql, new { groupsJson = criteria.GroupsJson, playlistId = criteria.PlaylistId }, transaction, cancellationToken);
        }

        foreach (PendingTagWrite pending in change.PendingWrites)
        {
            await pendingTagWrites.AddAsync(pending.TrackId, pending.Fields, transaction, cancellationToken);
        }

        await LibraryCounterSql.UpdateGenreAsync(connection, targetId, transaction, cancellationToken);

        int deleted = await ExecuteAsync(DeleteSourceSql, new { sourceId }, transaction, cancellationToken);

        if (deleted != 1)
            throw new InvalidOperationException($"Genre {sourceId} not found.");
    }

    private async Task MoveGenrePresetAsync(long sourceId, long targetId, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        string scope = nameof(EqualizerScope.Genre);
        bool targetHasPreset = await connection.ExecuteScalarAsync<int>(Command(CountPresetsSql, new { scope, scopeId = targetId }, transaction, cancellationToken)) > 0;

        if (targetHasPreset)
        {
            await ExecuteAsync(DeletePresetSql, new { scope, scopeId = sourceId }, transaction, cancellationToken);

            return;
        }

        await ExecuteAsync(MovePresetSql, new { scope, scopeId = targetId, fromId = sourceId }, transaction, cancellationToken);
    }

    private Task<int> ExecuteAsync(string sql, object parameters, IDbTransaction transaction, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(Command(sql, parameters, transaction, cancellationToken));

    private static CommandDefinition Command(string sql, object parameters, IDbTransaction transaction, CancellationToken cancellationToken) =>
        new(sql, parameters, transaction, cancellationToken: cancellationToken);
}