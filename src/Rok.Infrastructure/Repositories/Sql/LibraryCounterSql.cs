namespace Rok.Infrastructure.Repositories.Sql;

/// <summary>
/// SQL that recomputes the counters of artists, albums and genres inside an open transaction of the shared connection.
/// The rules are the ones of <c>Statistics</c> in the import.
/// </summary>
internal static class LibraryCounterSql
{
    internal const string RefreshPlaylistsSql = "UPDATE playlists SET trackCount = (SELECT COUNT(*) FROM playlistTracks pt WHERE pt.playlistId = playlists.id), duration = COALESCE((SELECT SUM(t.duration) FROM playlistTracks pt INNER JOIN tracks t ON t.id = pt.trackId WHERE pt.playlistId = playlists.id), 0) WHERE id IN @ids";

    internal const string UpdateAlbumSql = "UPDATE albums SET trackCount = (SELECT COUNT(*) FROM tracks WHERE albumId = @albumId), duration = (SELECT COALESCE(SUM(duration), 0) FROM tracks WHERE albumId = @albumId) WHERE id = @albumId";

    internal const string UpdateArtistSql = """
        UPDATE artists SET
            trackCount = (SELECT COUNT(*) FROM tracks WHERE artistId = @artistId),
            totalDurationSeconds = (SELECT COALESCE(SUM(duration), 0) FROM tracks WHERE artistId = @artistId),
            albumCount = (SELECT COUNT(*) FROM albums WHERE artistId = @artistId AND isCompilation = 0 AND isLive = 0 AND isBestof = 0),
            bestofCount = (SELECT COUNT(*) FROM albums WHERE artistId = @artistId AND isBestof = 1 AND isCompilation = 0),
            liveCount = (SELECT COUNT(*) FROM albums WHERE artistId = @artistId AND isLive = 1 AND isCompilation = 0),
            compilationCount = (SELECT COUNT(*) FROM albums WHERE artistId = @artistId AND isCompilation = 1),
            yearMini = NULLIF((SELECT MIN(year) FROM albums WHERE artistId = @artistId AND year IS NOT NULL AND isCompilation = 0 AND isLive = 0 AND isBestof = 0), 0),
            yearMaxi = NULLIF((SELECT MAX(year) FROM albums WHERE artistId = @artistId AND year IS NOT NULL AND isCompilation = 0 AND isLive = 0 AND isBestof = 0), 0)
        WHERE id = @artistId
        """;

    internal const string UpdateGenreArtistCountSql = "UPDATE genres SET artistCount = (SELECT COUNT(*) FROM artists WHERE genreId = @genreId AND EXISTS (SELECT 1 FROM tracks WHERE tracks.artistId = artists.id)) WHERE id = @genreId";

    private const string SelectGenresOfArtistsSql = "SELECT DISTINCT genreId FROM artists WHERE id IN @artistIds AND genreId IS NOT NULL";

    internal const string UpdateGenreAlbumCountersSql = """
        UPDATE genres SET
            albumCount = (SELECT COUNT(*) FROM albums WHERE genreId = @genreId AND isCompilation = 0 AND isLive = 0 AND isBestof = 0),
            bestofCount = (SELECT COUNT(*) FROM albums WHERE genreId = @genreId AND isBestof = 1 AND isCompilation = 0),
            liveCount = (SELECT COUNT(*) FROM albums WHERE genreId = @genreId AND isLive = 1 AND isCompilation = 0),
            compilationCount = (SELECT COUNT(*) FROM albums WHERE genreId = @genreId AND isCompilation = 1)
        WHERE id = @genreId
        """;

    internal const string UpdateGenreTrackCountersSql = """
        UPDATE genres SET
            trackCount = (SELECT COUNT(*) FROM tracks WHERE genreId = @genreId),
            totalDurationSeconds = (SELECT COALESCE(SUM(duration), 0) FROM tracks WHERE genreId = @genreId)
        WHERE id = @genreId
        """;

    internal const string RecountAllAlbumsSql = """
        UPDATE albums SET trackCount = n.trackCount, duration = n.duration
        FROM (
            SELECT b.id, COUNT(t.id) AS trackCount, COALESCE(SUM(t.duration), 0) AS duration
            FROM albums b LEFT JOIN tracks t ON t.albumId = b.id
            GROUP BY b.id
        ) n
        WHERE albums.id = n.id AND (albums.trackCount IS NOT n.trackCount OR albums.duration IS NOT n.duration)
        """;

    internal const string RecountAllArtistsSql = """
        WITH t AS (
            SELECT artistId AS id, COUNT(*) AS trackCount, SUM(duration) AS duration
            FROM tracks WHERE artistId IS NOT NULL GROUP BY artistId
        ),
        b AS (
            SELECT artistId AS id,
                SUM(isCompilation = 0 AND isLive = 0 AND isBestof = 0) AS albumCount,
                SUM(isBestof = 1 AND isCompilation = 0) AS bestofCount,
                SUM(isLive = 1 AND isCompilation = 0) AS liveCount,
                SUM(isCompilation = 1) AS compilationCount,
                NULLIF(MIN(CASE WHEN isCompilation = 0 AND isLive = 0 AND isBestof = 0 THEN year END), 0) AS yearMini,
                NULLIF(MAX(CASE WHEN isCompilation = 0 AND isLive = 0 AND isBestof = 0 THEN year END), 0) AS yearMaxi
            FROM albums WHERE artistId IS NOT NULL GROUP BY artistId
        ),
        n AS (
            SELECT a.id,
                COALESCE(t.trackCount, 0) AS trackCount, COALESCE(t.duration, 0) AS duration,
                COALESCE(b.albumCount, 0) AS albumCount, COALESCE(b.bestofCount, 0) AS bestofCount,
                COALESCE(b.liveCount, 0) AS liveCount, COALESCE(b.compilationCount, 0) AS compilationCount,
                b.yearMini, b.yearMaxi
            FROM artists a LEFT JOIN t ON t.id = a.id LEFT JOIN b ON b.id = a.id
        )
        UPDATE artists SET
            trackCount = n.trackCount, totalDurationSeconds = n.duration, albumCount = n.albumCount, bestofCount = n.bestofCount,
            liveCount = n.liveCount, compilationCount = n.compilationCount, yearMini = n.yearMini, yearMaxi = n.yearMaxi
        FROM n
        WHERE artists.id = n.id AND (
            artists.trackCount IS NOT n.trackCount OR artists.totalDurationSeconds IS NOT n.duration OR
            artists.albumCount IS NOT n.albumCount OR artists.bestofCount IS NOT n.bestofCount OR
            artists.liveCount IS NOT n.liveCount OR artists.compilationCount IS NOT n.compilationCount OR
            artists.yearMini IS NOT n.yearMini OR artists.yearMaxi IS NOT n.yearMaxi)
        """;

    internal const string RecountAllGenresSql = """
        WITH t AS (
            SELECT genreId AS id, COUNT(*) AS trackCount, SUM(duration) AS duration
            FROM tracks WHERE genreId IS NOT NULL GROUP BY genreId
        ),
        b AS (
            SELECT genreId AS id,
                SUM(isCompilation = 0 AND isLive = 0 AND isBestof = 0) AS albumCount,
                SUM(isBestof = 1 AND isCompilation = 0) AS bestofCount,
                SUM(isLive = 1 AND isCompilation = 0) AS liveCount,
                SUM(isCompilation = 1) AS compilationCount
            FROM albums WHERE genreId IS NOT NULL GROUP BY genreId
        ),
        r AS (
            SELECT genreId AS id, COUNT(*) AS artistCount
            FROM artists WHERE genreId IS NOT NULL AND EXISTS (SELECT 1 FROM tracks WHERE tracks.artistId = artists.id)
            GROUP BY genreId
        ),
        n AS (
            SELECT g.id,
                COALESCE(t.trackCount, 0) AS trackCount, COALESCE(t.duration, 0) AS duration, COALESCE(r.artistCount, 0) AS artistCount,
                COALESCE(b.albumCount, 0) AS albumCount, COALESCE(b.bestofCount, 0) AS bestofCount,
                COALESCE(b.liveCount, 0) AS liveCount, COALESCE(b.compilationCount, 0) AS compilationCount
            FROM genres g LEFT JOIN t ON t.id = g.id LEFT JOIN b ON b.id = g.id LEFT JOIN r ON r.id = g.id
        )
        UPDATE genres SET
            trackCount = n.trackCount, totalDurationSeconds = n.duration, artistCount = n.artistCount, albumCount = n.albumCount,
            bestofCount = n.bestofCount, liveCount = n.liveCount, compilationCount = n.compilationCount
        FROM n
        WHERE genres.id = n.id AND (
            genres.trackCount IS NOT n.trackCount OR genres.totalDurationSeconds IS NOT n.duration OR
            genres.artistCount IS NOT n.artistCount OR genres.albumCount IS NOT n.albumCount OR
            genres.bestofCount IS NOT n.bestofCount OR genres.liveCount IS NOT n.liveCount OR
            genres.compilationCount IS NOT n.compilationCount)
        """;

    /// <summary>
    /// Recomputes the counters of every album, artist and genre in three set-based statements, writing only the rows that differ.
    /// </summary>
    /// <returns>The number of rows corrected.</returns>
    public static async Task<int> RecountAllAsync(IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        int corrected = await connection.ExecuteAsync(new CommandDefinition(RecountAllAlbumsSql, transaction: transaction, cancellationToken: cancellationToken));
        corrected += await connection.ExecuteAsync(new CommandDefinition(RecountAllArtistsSql, transaction: transaction, cancellationToken: cancellationToken));
        corrected += await connection.ExecuteAsync(new CommandDefinition(RecountAllGenresSql, transaction: transaction, cancellationToken: cancellationToken));

        return corrected;
    }

    /// <summary>Recomputes track count and duration of an album.</summary>
    public static Task UpdateAlbumAsync(IDbConnection connection, long albumId, IDbTransaction transaction, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(UpdateAlbumSql, new { albumId }, transaction, cancellationToken: cancellationToken));

    /// <summary>Recomputes every counter and the year range of an artist.</summary>
    public static Task UpdateArtistAsync(IDbConnection connection, long artistId, IDbTransaction transaction, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(UpdateArtistSql, new { artistId }, transaction, cancellationToken: cancellationToken));

    /// <summary>Recomputes the artist count of a genre.</summary>
    public static Task UpdateGenreArtistCountAsync(IDbConnection connection, long genreId, IDbTransaction transaction, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(UpdateGenreArtistCountSql, new { genreId }, transaction, cancellationToken: cancellationToken));

    /// <summary>Recomputes the artist count of the genres carried by the given artists.</summary>
    public static async Task UpdateGenresOfArtistsAsync(IDbConnection connection, IReadOnlyCollection<long> artistIds, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        if (artistIds.Count == 0)
            return;

        long[] genreIds = [.. await connection.QueryAsync<long>(new CommandDefinition(SelectGenresOfArtistsSql, new { artistIds }, transaction, cancellationToken: cancellationToken))];

        foreach (long genreId in genreIds)
        {
            await UpdateGenreArtistCountAsync(connection, genreId, transaction, cancellationToken);
        }
    }

    /// <summary>Recomputes the album counters (albums, best of, live, compilations) of a genre.</summary>
    public static Task UpdateGenreAlbumCountersAsync(IDbConnection connection, long genreId, IDbTransaction transaction, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(UpdateGenreAlbumCountersSql, new { genreId }, transaction, cancellationToken: cancellationToken));

    /// <summary>Recomputes every counter of a genre: tracks, duration, artists and albums.</summary>
    public static async Task UpdateGenreAsync(IDbConnection connection, long genreId, IDbTransaction transaction, CancellationToken cancellationToken)
    {
        await connection.ExecuteAsync(new CommandDefinition(UpdateGenreTrackCountersSql, new { genreId }, transaction, cancellationToken: cancellationToken));
        await UpdateGenreArtistCountAsync(connection, genreId, transaction, cancellationToken);
        await UpdateGenreAlbumCountersAsync(connection, genreId, transaction, cancellationToken);
    }
}