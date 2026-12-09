using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.Repositories.Sql;
using Rok.Shared.Extensions;

namespace Rok.Infrastructure.Repositories;

/// <summary>Dapper repository of the replacement of an album by a rip, on the connection it is given.</summary>
public class AlbumReplacementRepository(IDbConnection connection, TimeProvider timeProvider) : IAlbumReplacementRepository
{
    private const string SelectHeadersSql = """
        SELECT al.id AS Id, al.name AS Name, IFNULL(ar.name, '') AS ArtistName, g.name AS GenreName, IFNULL(ar.renamePendingFrom, '') AS RenamePendingFrom
        FROM albums al
        LEFT JOIN artists ar ON ar.id = al.artistId
        LEFT JOIN genres g ON g.id = al.genreId
        """;

    private const string SelectAlbumSql = SelectHeadersSql + " WHERE al.id = @albumId";

    private const string SelectTracksSql = """
        SELECT t.id AS Id, IFNULL(t.title, '') AS Title, t.trackNumber AS TrackNumber, IFNULL(t.duration, 0) AS Duration, IFNULL(t.bitrate, 0) AS Bitrate,
               t.musicFile AS MusicFile, IFNULL(ar.name, '') AS ArtistName, g.name AS GenreName
        FROM tracks t
        LEFT JOIN artists ar ON ar.id = t.artistId
        LEFT JOIN genres g ON g.id = t.genreId
        WHERE t.albumId = @albumId
        ORDER BY t.trackNumber, t.id
        """;

    private const string HasPendingWritesSql = "SELECT EXISTS (SELECT 1 FROM pendingTagWrites p INNER JOIN tracks t ON t.id = p.trackId WHERE t.albumId = @albumId)";
    private const string SelectSiblingNamesSql = "SELECT name FROM albums WHERE id <> @albumId AND artistId = (SELECT artistId FROM albums WHERE id = @albumId)";
    private const string UpdateTrackFileSql = "UPDATE tracks SET musicFile = @musicFile WHERE id = @id";
    private const string UpdateAlbumNameSql = "UPDATE albums SET name = @name, editDate = @now WHERE id = @id";
    private const string ResetDominantColorSql = "UPDATE albums SET pictureDominantColor = NULL WHERE id = @id";

    public async Task<IReadOnlyList<LibraryAlbum>> GetAlbumHeadersAsync(CancellationToken cancellationToken = default)
    {
        EnsureOpen();

        IEnumerable<AlbumRow> rows = await connection.QueryAsync<AlbumRow>(new CommandDefinition(SelectHeadersSql, cancellationToken: cancellationToken));

        return [.. rows.Select(row => ToAlbum(row, [], false))];
    }

    public async Task<LibraryAlbum?> GetAlbumAsync(long albumId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(albumId);
        EnsureOpen();

        AlbumRow? row = await connection.QueryFirstOrDefaultAsync<AlbumRow>(new CommandDefinition(SelectAlbumSql, new { albumId }, cancellationToken: cancellationToken));

        if (row is null)
            return null;

        IEnumerable<TrackRow> trackRows = await connection.QueryAsync<TrackRow>(new CommandDefinition(SelectTracksSql, new { albumId }, cancellationToken: cancellationToken));
        long hasPending = await connection.ExecuteScalarAsync<long>(new CommandDefinition(HasPendingWritesSql, new { albumId }, cancellationToken: cancellationToken));

        List<LibraryTrack> tracks = [.. trackRows.Select(t => new LibraryTrack(t.Id, t.Title, t.TrackNumber is { } number ? (int)number : null, t.Duration, t.Bitrate, t.MusicFile, t.ArtistName, t.GenreName))];

        return ToAlbum(row, tracks, hasPending != 0);
    }

    public async Task<bool> IsAlbumNameTakenAsync(long albumId, string name, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(albumId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        EnsureOpen();

        IEnumerable<string> names = await connection.QueryAsync<string>(new CommandDefinition(SelectSiblingNamesSql, new { albumId }, cancellationToken: cancellationToken));
        string key = name.ToIndexKey();

        return names.Any(other => other.ToIndexKey() == key);
    }

    public async Task RecordAsync(ReplaceAlbumPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        EnsureOpen();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            foreach (TrackReplacement replacement in plan.Replacements)
            {
                int updated = await connection.ExecuteAsync(new CommandDefinition(UpdateTrackFileSql, new { musicFile = replacement.Destination, id = replacement.Track.Id }, transaction, cancellationToken: cancellationToken));

                if (updated != 1)
                    throw new InvalidOperationException($"Track {replacement.Track.Id} not found.");
            }

            if (plan.RemovedTracks.Count > 0)
            {
                long[] removedIds = [.. plan.RemovedTracks.Select(t => t.Id)];
                int deleted = await TrackDeletionSql.DeleteAsync(connection, removedIds, transaction, cancellationToken);

                if (deleted != removedIds.Length)
                    throw new InvalidOperationException($"{removedIds.Length - deleted} removed tracks of album {plan.Album?.Id} not found.");

                await LibraryCounterSql.RecountAllAsync(connection, transaction, cancellationToken);
            }

            if (plan.Album is not null && !string.Equals(plan.Album.Name, plan.NewAlbumName, StringComparison.Ordinal))
            {
                DateTime now = timeProvider.GetUtcNow().UtcDateTime;
                int updated = await connection.ExecuteAsync(new CommandDefinition(UpdateAlbumNameSql, new { name = plan.NewAlbumName, now, id = plan.Album.Id }, transaction, cancellationToken: cancellationToken));

                if (updated != 1)
                    throw new InvalidOperationException($"Album {plan.Album.Id} not found.");
            }

            if (plan.Album is not null && plan.Cover is not null)
                await connection.ExecuteAsync(new CommandDefinition(ResetDominantColorSql, new { id = plan.Album.Id }, transaction, cancellationToken: cancellationToken));

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private void EnsureOpen()
    {
        if (connection.State == ConnectionState.Closed)
            connection.Open();
    }

    private static LibraryAlbum ToAlbum(AlbumRow row, IReadOnlyList<LibraryTrack> tracks, bool hasPendingTagWrites) =>
        new(row.Id, row.Name, row.ArtistName, row.GenreName, row.RenamePendingFrom.Length > 0, tracks, hasPendingTagWrites);

    private sealed class AlbumRow
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string ArtistName { get; set; } = string.Empty;

        public string? GenreName { get; set; }

        public string RenamePendingFrom { get; set; } = string.Empty;
    }

    private sealed class TrackRow
    {
        public long Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public long? TrackNumber { get; set; }

        public long Duration { get; set; }

        public long Bitrate { get; set; }

        public string MusicFile { get; set; } = string.Empty;

        public string ArtistName { get; set; } = string.Empty;

        public string? GenreName { get; set; }
    }
}