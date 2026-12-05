using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.Repositories;

/// <summary>Writes the repairs of the library health screen on the shared connection, one transaction per call.</summary>
public class LibraryRepairRepository(IDbConnection connection, ILogger<LibraryRepairRepository> logger) : ILibraryRepairRepository
{
    internal const string RemoveMissingPlaylistEntriesSql = "DELETE FROM playlistTracks WHERE playlistId IN @ids AND NOT EXISTS (SELECT 1 FROM tracks t WHERE t.id = playlistTracks.trackId)";

    private const string SelectPlaylistsOfTracksSql = "SELECT DISTINCT playlistId FROM playlistTracks WHERE trackId IN @ids";

    private const string SelectAlbumOwnersSql = "SELECT artistId AS ArtistId, genreId AS GenreId FROM albums WHERE id IN @ids";

    private const string DeleteEmptyAlbumsSql = "DELETE FROM albums WHERE id IN @ids AND NOT EXISTS (SELECT 1 FROM tracks t WHERE t.albumId = albums.id)";

    private const string DeleteEmptyArtistsSql = "DELETE FROM artists WHERE id IN @ids AND NOT EXISTS (SELECT 1 FROM tracks t WHERE t.artistId = artists.id)";

    private const string DeleteEmptyGenresSql = "DELETE FROM genres WHERE id IN @ids AND NOT EXISTS (SELECT 1 FROM tracks t WHERE t.genreId = genres.id)";

    private const int ChunkSize = 500;

    private sealed record AlbumOwners(long? ArtistId, long? GenreId);

    /// <inheritdoc />
    public Task<int> RecountAlbumsAsync(IReadOnlyCollection<long> albumIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(albumIds);

        return RunInTransactionAsync("album recount", async transaction =>
        {
            int updated = 0;

            foreach (long albumId in albumIds)
            {
                updated += await connection.ExecuteAsync(new CommandDefinition(LibraryCounterSql.UpdateAlbumSql, new { albumId }, transaction, cancellationToken: cancellationToken));
            }

            return updated;
        });
    }

    /// <inheritdoc />
    public Task<int> RemoveMissingPlaylistEntriesAsync(IReadOnlyCollection<long> playlistIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlistIds);

        return RunInTransactionAsync("playlist cleanup", async transaction =>
        {
            int removed = 0;

            foreach (long[] chunk in playlistIds.Chunk(ChunkSize))
            {
                removed += await connection.ExecuteAsync(new CommandDefinition(RemoveMissingPlaylistEntriesSql, new { ids = chunk }, transaction, cancellationToken: cancellationToken));
                await connection.ExecuteAsync(new CommandDefinition(LibraryCounterSql.RefreshPlaylistsSql, new { ids = chunk }, transaction, cancellationToken: cancellationToken));
            }

            return removed;
        });
    }

    /// <inheritdoc />
    public async Task<int> CountPlaylistsOfTracksAsync(IReadOnlyCollection<long> trackIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trackIds);

        if (trackIds.Count == 0)
            return 0;

        if (connection.State == ConnectionState.Closed)
            connection.Open();

        HashSet<long> playlists = [];

        foreach (long[] chunk in trackIds.Chunk(ChunkSize))
        {
            foreach (long playlistId in await connection.QueryAsync<long>(new CommandDefinition(SelectPlaylistsOfTracksSql, new { ids = chunk }, cancellationToken: cancellationToken)))
            {
                playlists.Add(playlistId);
            }
        }

        return playlists.Count;
    }

    /// <inheritdoc />
    public Task RefreshAfterTrackRemovalAsync(IReadOnlyCollection<long> albumIds, IReadOnlyCollection<long> artistIds, IReadOnlyCollection<long> genreIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(albumIds);
        ArgumentNullException.ThrowIfNull(artistIds);
        ArgumentNullException.ThrowIfNull(genreIds);

        return RunInTransactionAsync("refresh after track removal", async transaction =>
        {
            HashSet<long> artists = [.. artistIds];
            HashSet<long> genres = [.. genreIds];

            foreach (long[] chunk in albumIds.Chunk(ChunkSize))
            {
                foreach (AlbumOwners owners in await connection.QueryAsync<AlbumOwners>(new CommandDefinition(SelectAlbumOwnersSql, new { ids = chunk }, transaction, cancellationToken: cancellationToken)))
                {
                    if (owners.ArtistId is long artistId)
                        artists.Add(artistId);

                    if (owners.GenreId is long genreId)
                        genres.Add(genreId);
                }

                await connection.ExecuteAsync(new CommandDefinition(DeleteEmptyAlbumsSql, new { ids = chunk }, transaction, cancellationToken: cancellationToken));
            }

            foreach (long albumId in albumIds)
            {
                await LibraryCounterSql.UpdateAlbumAsync(connection, albumId, transaction, cancellationToken);
            }

            foreach (long[] chunk in artists.Chunk(ChunkSize))
            {
                await connection.ExecuteAsync(new CommandDefinition(DeleteEmptyArtistsSql, new { ids = chunk }, transaction, cancellationToken: cancellationToken));
            }

            foreach (long artistId in artists)
            {
                await LibraryCounterSql.UpdateArtistAsync(connection, artistId, transaction, cancellationToken);
            }

            foreach (long[] chunk in genres.Chunk(ChunkSize))
            {
                await connection.ExecuteAsync(new CommandDefinition(DeleteEmptyGenresSql, new { ids = chunk }, transaction, cancellationToken: cancellationToken));
            }

            foreach (long genreId in genres)
            {
                await LibraryCounterSql.UpdateGenreAsync(connection, genreId, transaction, cancellationToken);
            }

            return 0;
        });
    }

    private async Task<int> RunInTransactionAsync(string operation, Func<IDbTransaction, Task<int>> work)
    {
        if (connection.State == ConnectionState.Closed)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            int result = await work(transaction);

            transaction.Commit();

            return result;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Library repair ({Operation}) failed, rolling back", operation);
            transaction.Rollback();
            throw;
        }
    }
}