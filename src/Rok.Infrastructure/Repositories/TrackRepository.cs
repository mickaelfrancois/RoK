using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Randomizer;
using Rok.Application.Tag;

namespace Rok.Infrastructure.Repositories;

public class TrackRepository(IDbConnection db, [FromKeyedServices("BackgroundConnection")] IDbConnection backgroundDb, ILogger<TrackRepository> logger, TimeProvider timeProvider) : GenericRepository<TrackEntity>(db, backgroundDb, null, logger, timeProvider), ITrackRepository
{
    private const string UpdateScoreSql = "UPDATE tracks SET score = @score WHERE Id = @id";
    private const string UpdateLastListenSql = "UPDATE tracks SET listenCount = listenCount + 1, lastListen = @lastListen WHERE Id = @id";
    private const string ResetListenCountSql = "UPDATE tracks SET listenCount = 0";
    private const string UpdateSkipCountSql = "UPDATE tracks SET skipCount = skipCount + 1, lastSkip = @lastSkip WHERE Id = @id";
    private const string UpdateFileDateSql = "UPDATE tracks SET fileDate = @fileDate WHERE id = @id";
    private const string UpdateFileInfoSql = "UPDATE tracks SET fileDate = @fileDate, size = @size WHERE id = @id";
    private const string UpdateTagFieldsAndFileInfoSql = "UPDATE tracks SET title = @title, trackNumber = @trackNumber, disc = @disc, composers = @composers, bpm = @bpm, fileDate = @fileDate, size = @size, editDate = @editDate WHERE id = @id";
    private const string UpdateGetLyricsLastAttemptSql = "UPDATE tracks SET getLyricsLastAttempt = @lastAttemptDate WHERE id = @id";
    private const string UpdateImportedFieldsSql = "UPDATE tracks SET artistId = @ArtistId, albumId = @AlbumId, genreId = @GenreId, title = @Title, trackNumber = @TrackNumber, duration = @Duration, size = @Size, bitrate = @Bitrate, fileDate = @FileDate, disc = @Disc, bpm = @Bpm, composers = @Composers, sampleRate = @SampleRate, bitsPerSample = @BitsPerSample, channels = @Channels, replayGainTrackGain = @ReplayGainTrackGain, replayGainTrackPeak = @ReplayGainTrackPeak, hasCompilationFlag = @HasCompilationFlag, editDate = @EditDate WHERE id = @Id";
    private const string SelectPlaylistsOfTracksSql = "SELECT DISTINCT playlistId FROM playlistTracks WHERE trackId IN @ids";
    private const string DeletePlaylistTracksOfTracksSql = "DELETE FROM playlistTracks WHERE trackId IN @ids";
    private const string DeleteTracksSql = "DELETE FROM tracks WHERE id IN @ids";
    private const string RefreshPlaylistCountersSql = "UPDATE playlists SET trackCount = (SELECT COUNT(*) FROM playlistTracks pt WHERE pt.playlistId = playlists.id), duration = COALESCE((SELECT SUM(t.duration) FROM playlistTracks pt INNER JOIN tracks t ON t.id = pt.trackId WHERE pt.playlistId = playlists.id), 0) WHERE id IN @ids";
    private const int DeleteChunkSize = 500;
    private const string DefaultGroupBy = " GROUP BY tracks.id ";
    private const string SelectPendingTagWritesSql = "SELECT p.trackId AS TrackId, p.fields AS Fields FROM pendingTagWrites p INNER JOIN tracks t ON t.id = p.trackId";

    private sealed record PendingTagWriteRow(long TrackId, long Fields);

    public async Task<IEnumerable<TrackEntity>> SearchAsync(string name, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        if (string.IsNullOrWhiteSpace(name))
            return [];

        name = $"%{name.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
        string sql = GetSelectQuery() + @" WHERE tracks.title LIKE @name ESCAPE '\' " + DefaultGroupBy;

        return await ExecuteQueryAsync(sql, kind, new { name });
    }

    public async Task<IEnumerable<TrackEntity>> GetByPlaylistIdAsync(long playlistId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(playlistId);

        string sql = GetSelectQuery() +
                     "INNER JOIN playlisttracks AS pt ON pt.trackId = tracks.id AND pt.playlistId = @playlistId " +
                     DefaultGroupBy +
                     " ORDER BY pt.position, pt.id";

        return await ExecuteQueryAsync(sql, kind, new { playlistId });
    }

    public new Task<TrackEntity?> GetByNameAsync(string name, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        string sql = GetSelectQuery("title") + DefaultGroupBy;
        return QuerySingleOrDefaultAsync(sql, kind, new { title = name });
    }

    public async Task<IEnumerable<TrackEntity>> GetByGenreIdAsync(long genreId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        string sql = GetSelectQuery() +
                     $"WHERE tracks.genreId = @genreId" + DefaultGroupBy;

        return await ExecuteQueryAsync(sql, kind, new { genreId });
    }

    public async Task<IEnumerable<TrackEntity>> GetByArtistIdAsync(long artistId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        string sql = GetSelectQuery() +
                     "WHERE tracks.artistId = @artistId " +
                     DefaultGroupBy +
                     " ORDER BY albums.year DESC, tracks.albumId, tracks.trackNumber ASC";

        return await ExecuteQueryAsync(sql, kind, new { artistId });
    }

    public async Task<IEnumerable<TrackEntity>> GetByArtistIdAsync(IEnumerable<long> artistIds, int limit, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        if (artistIds == null)
            return Enumerable.Empty<TrackEntity>();

        var idsList = artistIds.ToList();
        if (idsList.Count == 0)
            return Enumerable.Empty<TrackEntity>();

        int sampleCount = Math.Min(idsList.Count, Math.Max(limit * 5, 500));
        List<long> sampledArtistsIds = SamplingHelper.SamplePartialFisherYates(idsList, sampleCount);

        string sql = GetSelectQuery() +
                     "WHERE tracks.artistId IN @sampledArtistsIds " +
                     DefaultGroupBy +
                     "ORDER BY RANDOM() " +
                     "LIMIT @limit";

        return await ExecuteQueryAsync(sql, kind, new { sampledArtistsIds, limit });
    }

    public async Task<IEnumerable<TrackEntity>> GetByAlbumIdAsync(long albumId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(albumId);

        // A single album plays in its track order; the multi-album overload below randomizes for cross-album diversity.
        string sql = GetSelectQuery() +
                     "WHERE tracks.albumId = @albumId " +
                     DefaultGroupBy +
                     " ORDER BY tracks.trackNumber ASC";

        return await ExecuteQueryAsync(sql, kind, new { albumId });
    }

    public async Task<IEnumerable<TrackEntity>> GetByAlbumIdAsync(IEnumerable<long> albumIds, int limit, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        if (albumIds == null)
            return Enumerable.Empty<TrackEntity>();

        var idsList = albumIds.ToList();
        if (idsList.Count == 0)
            return Enumerable.Empty<TrackEntity>();

        int sampleCount = Math.Min(idsList.Count, Math.Max(limit * 5, 500));
        List<long> sampledAlbumIds = SamplingHelper.SamplePartialFisherYates(idsList, sampleCount);

        string sql = GetSelectQuery() +
                     "WHERE tracks.albumId IN @sampledAlbumIds " +
                     DefaultGroupBy +
                     "ORDER BY RANDOM() " +
                     "LIMIT @limit";

        return await ExecuteQueryAsync(sql, kind, new { sampledAlbumIds, limit });
    }

    public Task<bool> UpdateScoreAsync(long id, int score, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateScoreSql, new { score, id }, kind);
    }

    public Task<bool> UpdateLastListenAsync(long id, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateLastListenSql, new { lastListen = _timeProvider.GetUtcNow().UtcDateTime, id }, kind);
    }

    public Task<bool> ResetListenCountAsync(RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        return ExecuteUpdateAsync(ResetListenCountSql, new { }, kind);
    }

    public Task<bool> UpdateSkipCountAsync(long id, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateSkipCountSql, new { lastSkip = _timeProvider.GetUtcNow().UtcDateTime, id }, kind);
    }

    public Task<bool> UpdateFileDateAsync(long id, DateTime fileDate, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateFileDateSql, new { fileDate, id }, kind);
    }

    public Task<bool> UpdateTagFieldsAndFileInfoAsync(long id, TagFieldValues values, DateTime fileDate, long size, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentException.ThrowIfNullOrWhiteSpace(values.Title);

        string? composers = string.IsNullOrEmpty(values.Composers) ? null : values.Composers;

        return ExecuteUpdateAsync(UpdateTagFieldsAndFileInfoSql, new { title = values.Title, trackNumber = values.TrackNumber, disc = values.Disc, composers, bpm = values.Bpm, fileDate, size, editDate = _timeProvider.GetLocalNow().DateTime, id }, kind);
    }

    public Task<bool> UpdateFileInfoAsync(long id, DateTime fileDate, long size, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateFileInfoSql, new { fileDate, size, id }, kind);
    }

    public Task<bool> UpdateImportedFieldsAsync(TrackEntity track, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(track.Id);

        return ExecuteUpdateAsync(UpdateImportedFieldsSql, track, kind);
    }

    public async Task<int> DeleteTracksAsync(IReadOnlyCollection<long> trackIds, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trackIds);

        if (trackIds.Count == 0)
            return 0;

        IDbConnection localConnection = ResolveConnection(kind);

        if (localConnection.State == ConnectionState.Closed)
            localConnection.Open();

        using IDbTransaction transaction = localConnection.BeginTransaction();

        try
        {
            int deleted = 0;
            HashSet<long> playlistIds = [];

            foreach (long[] chunk in trackIds.Chunk(DeleteChunkSize))
            {
                cancellationToken.ThrowIfCancellationRequested();

                playlistIds.UnionWith(await localConnection.QueryAsync<long>(SelectPlaylistsOfTracksSql, new { ids = chunk }, transaction));
                await localConnection.ExecuteAsync(DeletePlaylistTracksOfTracksSql, new { ids = chunk }, transaction);
                deleted += await localConnection.ExecuteAsync(DeleteTracksSql, new { ids = chunk }, transaction);
            }

            foreach (long[] chunk in playlistIds.Chunk(DeleteChunkSize))
            {
                await localConnection.ExecuteAsync(RefreshPlaylistCountersSql, new { ids = chunk }, transaction);
            }

            transaction.Commit();

            return deleted;
        }
        catch
        {
            try
            {
                transaction.Rollback();
            }
            catch (Exception rollbackException)
            {
                _logger.LogError(rollbackException, "Rollback of the track deletion failed");
            }

            throw;
        }
    }

    public Task<bool> UpdateGetLyricsLastAttemptAsync(long id, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateGetLyricsLastAttemptSql, new { lastAttemptDate = _timeProvider.GetUtcNow().UtcDateTime, id }, kind);
    }

    public async Task<TrackEntity?> GetByFilePathAsync(string filePath, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return null;

        string sql = GetSelectQuery() + " WHERE tracks.musicFile = @filePath COLLATE NOCASE " + DefaultGroupBy + " LIMIT 1";

        IDbConnection localConnection = ResolveConnection(RepositoryConnectionKind.Foreground);
        return await localConnection.QueryFirstOrDefaultAsync<TrackEntity>(new CommandDefinition(sql, new { filePath }, cancellationToken: cancellationToken));
    }

    public async Task<IEnumerable<PendingTagWrite>> GetPendingTagWritesAsync(RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        IDbConnection localConnection = ResolveConnection(kind);
        IEnumerable<PendingTagWriteRow> rows = await localConnection.QueryAsync<PendingTagWriteRow>(new CommandDefinition(SelectPendingTagWritesSql, transaction: _transaction));

        return rows.Select(r => new PendingTagWrite(r.TrackId, (Rok.Domain.Enums.ETagWriteFields)(int)r.Fields)).ToList();
    }

    public override string GetSelectQuery(string? whereParam = null)
    {
        string query = """
                SELECT tracks.*,
                     albums.name AS albumName, albums.isFavorite AS isAlbumFavorite, albums.isCompilation AS isAlbumCompilation, albums.isLive AS isAlbumLive,
                     albums.replayGainAlbumGain AS replayGainAlbumGain, albums.replayGainAlbumPeak AS replayGainAlbumPeak,
                     artists.name AS artistName, artists.isFavorite AS isArtistFavorite, 
                     genres.name AS genreName, genres.isFavorite AS isGenreFavorite, 
                     countries.code AS countryCode, countries.english AS countryName,
                     GROUP_CONCAT(DISTINCT tags.Name) AS TagsAsString
                     FROM tracks 
                     LEFT JOIN artists ON artists.Id = tracks.artistId 
                     LEFT JOIN albums ON albums.Id = tracks.albumId 
                     LEFT JOIN genres ON genres.Id = tracks.genreId 
                     LEFT JOIN countries ON countries.Id = artists.countryId 
                     LEFT JOIN trackTags ON tracks.id = trackTags.trackId
                     LEFT JOIN tags ON trackTags.tagId = tags.id 
                """;

        if (!string.IsNullOrEmpty(whereParam))
            query += $" WHERE tracks.{whereParam} = @{whereParam}";

        return query;
    }

    public override string GetDefaultGroupBy()
    {
        return DefaultGroupBy;
    }

    public override string GetTableName()
    {
        return "tracks";
    }
}