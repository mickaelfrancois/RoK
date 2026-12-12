using Rok.Application.Features.Scrobbling;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;

namespace Rok.Infrastructure.Repositories;

/// <summary>
/// Dapper repository of <c>scrobbleQueue</c>. It opens its own short-lived connection per call instead of
/// sharing the app's singleton connections, so it is safe to use from any background thread without dispatch.
/// </summary>
public sealed class ScrobbleQueueRepository : IScrobbleQueueRepository
{
    private const string InsertSql = """
        INSERT OR IGNORE INTO scrobbleQueue (service, artist, title, album, albumArtist, trackNumber, durationSeconds, startedAtUnix, attempts, createdAtUnix)
        VALUES (@service, @artist, @title, @album, @albumArtist, @trackNumber, @durationSeconds, @startedAtUnix, 0, @createdAtUnix)
        """;

    private const string SelectBatchSql = """
        SELECT id, service, artist, title, album, albumArtist, trackNumber, durationSeconds, startedAtUnix, attempts
        FROM scrobbleQueue
        WHERE service = @service
        ORDER BY startedAtUnix, id
        LIMIT @max
        """;

    private readonly Func<IDbConnection> _connectionFactory;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="ScrobbleQueueRepository"/> class.</summary>
    /// <param name="connectionFactory">Creates a new, not yet opened, connection to the app database on each call.</param>
    /// <param name="timeProvider">Clock used to stamp the creation of a row.</param>
    public ScrobbleQueueRepository(Func<IDbConnection> connectionFactory, TimeProvider timeProvider)
    {
        _connectionFactory = connectionFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<bool> AddAsync(ScrobbleEntry entry, CancellationToken ct)
    {
        using var connection = _connectionFactory();
        connection.Open();

        var parameters = new
        {
            service = (int)entry.Service,
            artist = entry.Artist,
            title = entry.Title,
            album = entry.Album,
            albumArtist = entry.AlbumArtist,
            trackNumber = entry.TrackNumber,
            durationSeconds = entry.DurationSeconds,
            startedAtUnix = entry.StartedAtUnix,
            createdAtUnix = _timeProvider.GetUtcNow().ToUnixTimeSeconds()
        };

        int rows = await connection.ExecuteAsync(new CommandDefinition(InsertSql, parameters, cancellationToken: ct)).ConfigureAwait(false);

        return rows > 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<QueuedScrobble>> GetBatchAsync(EScrobbleService service, int max, CancellationToken ct)
    {
        using var connection = _connectionFactory();
        connection.Open();

        var command = new CommandDefinition(SelectBatchSql, new { service = (int)service, max }, cancellationToken: ct);
        var rows = await connection.QueryAsync<QueueRow>(command).ConfigureAwait(false);

        return rows
            .Select(r => new QueuedScrobble(
                r.Id,
                new ScrobbleEntry(
                    (EScrobbleService)r.Service,
                    r.Artist,
                    r.Title,
                    r.Album,
                    r.AlbumArtist,
                    r.TrackNumber,
                    r.DurationSeconds,
                    r.StartedAtUnix),
                r.Attempts))
            .ToList();
    }

    /// <inheritdoc />
    public async Task DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return;
        }

        using var connection = _connectionFactory();
        connection.Open();

        await connection.ExecuteAsync(new CommandDefinition("DELETE FROM scrobbleQueue WHERE id IN @ids", new { ids }, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task IncrementAttemptsAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return;
        }

        using var connection = _connectionFactory();
        connection.Open();

        await connection.ExecuteAsync(new CommandDefinition("UPDATE scrobbleQueue SET attempts = attempts + 1 WHERE id IN @ids", new { ids }, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> PurgeAsync(EScrobbleService service, CancellationToken ct)
    {
        using var connection = _connectionFactory();
        connection.Open();

        return await connection.ExecuteAsync(new CommandDefinition("DELETE FROM scrobbleQueue WHERE service = @service", new { service = (int)service }, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(EScrobbleService service, CancellationToken ct)
    {
        using var connection = _connectionFactory();
        connection.Open();

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM scrobbleQueue WHERE service = @service", new { service = (int)service }, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class QueueRow
    {
        public long Id { get; set; }

        public int Service { get; set; }

        public string Artist { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string? Album { get; set; }

        public string? AlbumArtist { get; set; }

        public int? TrackNumber { get; set; }

        public int DurationSeconds { get; set; }

        public long StartedAtUnix { get; set; }

        public int Attempts { get; set; }
    }
}