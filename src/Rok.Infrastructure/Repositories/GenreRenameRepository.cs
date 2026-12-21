using Microsoft.Extensions.Logging;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Infrastructure.Repositories;

public class GenreRenameRepository(IDbConnection connection, IPendingTagWriteRepository pendingTagWrites, TimeProvider timeProvider, ILogger<GenreRenameRepository> logger) : IGenreRenameRepository
{
    private const string UpdateGenreSql = "UPDATE genres SET name = @newName, editDate = @now WHERE id = @genreId";
    private const string UpdatePlaylistCriteriaSql = "UPDATE playlists SET groupsJson = @groupsJson WHERE id = @playlistId";

    public async Task ApplyAsync(GenreRenameDbChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(change.Criteria);
        ArgumentNullException.ThrowIfNull(change.PendingWrites);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(change.GenreId);
        ArgumentException.ThrowIfNullOrWhiteSpace(change.NewName);

        if (connection.State == ConnectionState.Closed)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            DateTime now = timeProvider.GetUtcNow().UtcDateTime;
            int updated = await connection.ExecuteAsync(new CommandDefinition(UpdateGenreSql, new { newName = change.NewName, now, genreId = change.GenreId }, transaction, cancellationToken: cancellationToken));

            if (updated != 1)
                throw new InvalidOperationException($"Genre {change.GenreId} not found.");

            foreach (PlaylistCriteriaChange criteria in change.Criteria)
            {
                await connection.ExecuteAsync(new CommandDefinition(UpdatePlaylistCriteriaSql, new { groupsJson = criteria.GroupsJson, playlistId = criteria.PlaylistId }, transaction, cancellationToken: cancellationToken));
            }

            foreach (PendingTagWrite pending in change.PendingWrites)
            {
                await pendingTagWrites.AddAsync(pending.TrackId, pending.Fields, transaction, cancellationToken);
            }

            transaction.Commit();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Genre {GenreId} rename to {NewName} failed, rolling back", change.GenreId, change.NewName);
            transaction.Rollback();
            throw;
        }
    }
}