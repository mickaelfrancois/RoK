using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Infrastructure.Repositories;

/// <summary>
/// Read-only Dapper repository for the library health analysis. It opens its own short-lived connection per call
/// instead of sharing the app's singleton connections, so it is safe to use from a background thread.
/// </summary>
public sealed class LibraryHealthRepository : ILibraryHealthRepository
{
    internal const string TracksSql = """
        SELECT t.id AS Id, t.title AS Title, t.artistId AS ArtistId, ar.name AS ArtistName,
               t.albumId AS AlbumId, al.name AS AlbumName,
               t.duration AS Duration, t.musicFile AS MusicFile, t.bitrate AS Bitrate, t.size AS Size,
               t.sampleRate AS SampleRate, t.bitsPerSample AS BitsPerSample,
               t.trackNumber AS TrackNumber, t.genreId AS GenreId
        FROM Tracks t
        LEFT JOIN Artists ar ON ar.id = t.artistId
        LEFT JOIN Albums al ON al.id = t.albumId
        """;

    internal const string AlbumsSql = """
        SELECT al.id AS Id, al.name AS Name, al.albumPath AS AlbumPath, al.year AS Year,
               al.genreId AS GenreId, al.artistId AS ArtistId, ar.name AS ArtistName, al.trackCount AS TrackCount
        FROM Albums al
        LEFT JOIN Artists ar ON ar.id = al.artistId
        """;

    internal const string ArtistsSql = """
        SELECT ar.id AS Id, ar.name AS Name, ar.renamePendingFrom AS RenamePendingFrom,
               (SELECT COUNT(*) FROM Tracks t WHERE t.artistId = ar.id) AS TrackCount,
               (SELECT COUNT(*) FROM Albums al WHERE al.artistId = ar.id) AS AlbumCount
        FROM Artists ar
        """;

    internal const string ArtistBiographiesSql = """
        SELECT ar.id AS Id, ar.biography AS Biography
        FROM Artists ar
        WHERE ar.id IN @ids AND ar.biography IS NOT NULL AND TRIM(ar.biography) <> ''
        """;

    internal const string PlaylistsWithMissingTracksSql = """
        SELECT p.id AS PlaylistId, p.name AS Name, COUNT(*) AS MissingTrackCount
        FROM PlaylistTracks pt
        INNER JOIN Playlists p ON p.id = pt.playlistId
        WHERE NOT EXISTS (SELECT 1 FROM Tracks t WHERE t.id = pt.trackId)
        GROUP BY p.id, p.name
        """;

    private readonly Func<IDbConnection> _connectionFactory;

    /// <summary>Initializes a new instance of the <see cref="LibraryHealthRepository"/> class.</summary>
    /// <param name="connectionFactory">Creates a new, not yet opened, connection to the app database on each call.</param>
    public LibraryHealthRepository(Func<IDbConnection> connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HealthTrackRow>> GetTracksAsync(CancellationToken ct)
    {
        var rows = await QueryAsync<TrackRow>(TracksSql, ct).ConfigureAwait(false);

        return rows
            .Select(r => new HealthTrackRow(
                r.Id,
                r.Title ?? string.Empty,
                r.ArtistId,
                r.ArtistName,
                r.AlbumId,
                r.AlbumName,
                r.Duration,
                r.MusicFile ?? string.Empty,
                r.Bitrate,
                r.Size,
                r.SampleRate,
                r.BitsPerSample,
                r.TrackNumber,
                r.GenreId))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HealthAlbumRow>> GetAlbumsAsync(CancellationToken ct)
    {
        var rows = await QueryAsync<AlbumRow>(AlbumsSql, ct).ConfigureAwait(false);

        return rows
            .Select(r => new HealthAlbumRow(r.Id, r.Name ?? string.Empty, r.AlbumPath ?? string.Empty, r.Year, r.GenreId, r.ArtistId, r.ArtistName, r.TrackCount))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HealthArtistRow>> GetArtistsAsync(CancellationToken ct)
    {
        var rows = await QueryAsync<ArtistRow>(ArtistsSql, ct).ConfigureAwait(false);

        return rows
            .Select(r => new HealthArtistRow(r.Id, r.Name ?? string.Empty, r.RenamePendingFrom, r.TrackCount, r.AlbumCount))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<long, string>> GetArtistBiographiesAsync(IReadOnlyCollection<long> artistIds, CancellationToken ct)
    {
        if (artistIds.Count == 0)
            return new Dictionary<long, string>();

        using var connection = _connectionFactory();
        connection.Open();

        var rows = await connection.QueryAsync<BiographyRow>(new CommandDefinition(ArtistBiographiesSql, new { ids = artistIds }, cancellationToken: ct)).ConfigureAwait(false);

        return rows.ToDictionary(r => r.Id, r => r.Biography ?? string.Empty);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HealthPlaylistRow>> GetPlaylistsWithMissingTracksAsync(CancellationToken ct)
    {
        var rows = await QueryAsync<PlaylistRow>(PlaylistsWithMissingTracksSql, ct).ConfigureAwait(false);

        return rows
            .Select(r => new HealthPlaylistRow(r.PlaylistId, r.Name ?? string.Empty, r.MissingTrackCount))
            .ToList();
    }

    private async Task<List<T>> QueryAsync<T>(string sql, CancellationToken ct)
    {
        using var connection = _connectionFactory();
        connection.Open();

        var rows = await connection.QueryAsync<T>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);

        return rows.AsList();
    }

    private sealed class TrackRow
    {
        public long Id { get; set; }

        public string? Title { get; set; }

        public long? ArtistId { get; set; }

        public string? ArtistName { get; set; }

        public long? AlbumId { get; set; }

        public string? AlbumName { get; set; }

        public long Duration { get; set; }

        public string? MusicFile { get; set; }

        public int Bitrate { get; set; }

        public long Size { get; set; }

        public int SampleRate { get; set; }

        public int BitsPerSample { get; set; }

        public int? TrackNumber { get; set; }

        public long? GenreId { get; set; }
    }

    private sealed class AlbumRow
    {
        public long Id { get; set; }

        public string? Name { get; set; }

        public string? AlbumPath { get; set; }

        public int? Year { get; set; }

        public long? GenreId { get; set; }

        public long? ArtistId { get; set; }

        public string? ArtistName { get; set; }

        public int TrackCount { get; set; }
    }

    private sealed class PlaylistRow
    {
        public long PlaylistId { get; set; }

        public string? Name { get; set; }

        public int MissingTrackCount { get; set; }
    }

    private sealed class BiographyRow
    {
        public long Id { get; set; }

        public string? Biography { get; set; }
    }

    private sealed class ArtistRow
    {
        public long Id { get; set; }

        public string? Name { get; set; }

        public string? RenamePendingFrom { get; set; }

        public int TrackCount { get; set; }

        public int AlbumCount { get; set; }
    }
}