using Microsoft.Extensions.Logging;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.Repositories;

public class ArtistGenreEditRepository(IDbConnection connection, IPendingTagWriteRepository pendingTagWrites, TimeProvider timeProvider, ILogger<ArtistGenreEditRepository> logger) : IArtistGenreEditRepository
{
    private const string InsertGenreSql = """
        INSERT INTO genres(name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate)
        VALUES (@name, 0, 0, 0, 0, 0, 0, 0, 0, 0, @now);
        SELECT last_insert_rowid();
        """;

    private const string UpdateArtistSql = "UPDATE artists SET genreId = @genreId, editDate = @now WHERE id = @artistId";
    private const string SelectGenreTracksSql = "SELECT id FROM tracks WHERE artistId = @artistId AND genreId IS @oldGenreId";
    private const string MoveTracksToGenreSql = "UPDATE tracks SET genreId = @newGenreId WHERE id IN @trackIds";
    private const string MoveEventsToGenreSql = "UPDATE ListeningEvents SET genreId = @newGenreId WHERE trackId IN @trackIds";
    private const string MoveAlbumsToGenreSql = "UPDATE albums SET genreId = @newGenreId WHERE artistId = @artistId AND genreId IS @oldGenreId";

    public async Task<ArtistGenreApplied> ApplyAsync(ArtistGenreDbChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(change.PendingWrites);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(change.ArtistId);

        if (change.NewGenreName is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(change.NewGenreName);
        else
            ArgumentNullException.ThrowIfNull(change.NewGenreId);

        if (connection.State == ConnectionState.Closed)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            ArtistGenreApplied applied = await ApplyInTransactionAsync(change, transaction, cancellationToken);

            transaction.Commit();

            return applied;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Genre change of artist {ArtistId} failed, rolling back", change.ArtistId);
            transaction.Rollback();
            throw;
        }
    }

    private async Task<ArtistGenreApplied> ApplyInTransactionAsync(ArtistGenreDbChange change, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        long artistId = change.ArtistId;
        long genreId;

        if (change.NewGenreName is not null)
            genreId = await connection.ExecuteScalarAsync<long>(Command(InsertGenreSql, new { name = change.NewGenreName, now }, transaction, cancellationToken));
        else
            genreId = change.NewGenreId!.Value;

        int updated = await connection.ExecuteAsync(Command(UpdateArtistSql, new { genreId, now, artistId }, transaction, cancellationToken));

        if (updated != 1)
            throw new InvalidOperationException($"Artist {artistId} not found.");

        if (genreId != change.OldGenreId)
        {
            await MoveTracksToGenreAsync(artistId, change.OldGenreId, genreId, transaction, cancellationToken);
            await connection.ExecuteAsync(Command(MoveAlbumsToGenreSql, new { newGenreId = genreId, artistId, oldGenreId = change.OldGenreId }, transaction, cancellationToken));
        }

        foreach (PendingTagWrite pending in change.PendingWrites)
        {
            await pendingTagWrites.AddAsync(pending.TrackId, pending.Fields, transaction, cancellationToken);
        }

        await UpdateCountersAsync(artistId, [change.OldGenreId, genreId], transaction, cancellationToken);

        return new ArtistGenreApplied(genreId);
    }

    private async Task MoveTracksToGenreAsync(long artistId, long? oldGenreId, long newGenreId, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        long[] trackIds = [.. await connection.QueryAsync<long>(Command(SelectGenreTracksSql, new { artistId, oldGenreId }, transaction, cancellationToken))];

        if (trackIds.Length == 0)
            return;

        await connection.ExecuteAsync(Command(MoveTracksToGenreSql, new { newGenreId, trackIds }, transaction, cancellationToken));
        await connection.ExecuteAsync(Command(MoveEventsToGenreSql, new { newGenreId, trackIds }, transaction, cancellationToken));
    }

    private async Task UpdateCountersAsync(long artistId, IEnumerable<long?> genreIds, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        await LibraryCounterSql.UpdateGenresOfArtistsAsync(connection, [artistId], transaction, cancellationToken);

        foreach (long genreId in genreIds.OfType<long>().Distinct())
        {
            await LibraryCounterSql.UpdateGenreAsync(connection, genreId, transaction, cancellationToken);
        }
    }

    private static CommandDefinition Command(string sql, object parameters, IDbTransaction transaction, CancellationToken cancellationToken) =>
        new(sql, parameters, transaction, cancellationToken: cancellationToken);
}