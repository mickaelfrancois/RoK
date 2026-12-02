using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;
using Rok.Domain.Interfaces.Entities;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.Repositories;

public class AlbumRepository(IDbConnection connection, [FromKeyedServices("BackgroundConnection")] IDbConnection backgroundConnection, ILogger<AlbumRepository> logger, TimeProvider timeProvider) : GenericRepository<AlbumEntity>(connection, backgroundConnection, null, logger, timeProvider), IAlbumRepository
{
    private const string UpdateFavoriteSql = "UPDATE albums SET isFavorite = @isFavorite WHERE Id = @id";
    private const string UpdateLastListenSql = "UPDATE albums SET listenCount = listenCount + 1, lastListen = @lastListen WHERE Id = @id";
    private const string ResetListenCountSql = "UPDATE albums SET listenCount = 0";
    private const string UpdateStatisticsSql = "UPDATE albums SET trackCount = @trackCount, duration = @duration WHERE id = @id";
    private const string UpdateMetadataAttemptSql = "UPDATE albums SET getMetaDataLastAttempt = @lastAttemptDate WHERE id = @id";
    private const string UpdateCompilationSql = "UPDATE albums SET isCompilation = @isCompilation, artistId = @artistId, compilationSource = @compilationSource WHERE id = @id";
    private const string UpdateAlbumPathSql = "UPDATE albums SET albumPath = @albumPath WHERE id = @id";
    private const string DeleteOrphansSql = "DELETE FROM albums WHERE id NOT IN (SELECT DISTINCT albumId FROM tracks WHERE albumId IS NOT NULL)";
    private const string DefaultGroupBy = " GROUP BY albums.id ";
    private const string UpdateDominantColorSql = "UPDATE albums SET pictureDominantColor = @colorValue WHERE Id = @id";
    private const string SelectAlbumOwnersSql = "SELECT artistId AS ArtistId, genreId AS GenreId FROM albums WHERE id = @albumId";

    private sealed class AlbumOwners
    {
        public long? ArtistId { get; init; }

        public long? GenreId { get; init; }
    }

    public async Task<IEnumerable<IAlbumEntity>> SearchAsync(string name, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        if (string.IsNullOrWhiteSpace(name))
            return [];

        name = $"%{name}%";
        string sql = GetSelectQuery() + " WHERE albums.name LIKE @name" + DefaultGroupBy;

        return await ExecuteQueryAsync(sql, kind, new { name });
    }

    public async Task<IEnumerable<IAlbumEntity>> GetByGenreIdAsync(long genreId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(genreId);

        string sql = GetSelectQuery("genreId") + DefaultGroupBy;

        return await ExecuteQueryAsync(sql, kind, new { genreId });
    }

    public async Task<IEnumerable<IAlbumEntity>> GetByArtistIdAsync(long artistId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(artistId);

        string sql = GetSelectQuery("artistId") + DefaultGroupBy + " ORDER BY albums.year DESC";

        return await ExecuteQueryAsync(sql, kind, new { artistId });
    }


    public Task<bool> UpdateFavoriteAsync(long id, bool isFavorite, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateFavoriteSql, new { isFavorite, id }, kind);
    }

    public Task<bool> UpdateLastListenAsync(long id, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateLastListenSql, new { lastListen = _timeProvider.GetUtcNow().UtcDateTime, id }, kind);
    }

    public Task<bool> UpdatePictureDominantColorAsync(long id, long? colorValue, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateDominantColorSql, new { colorValue, id }, kind);
    }

    public Task<bool> ResetListenCountAsync(RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        return ExecuteUpdateAsync(ResetListenCountSql, new { }, kind);
    }

    public Task<bool> UpdateStatisticsAsync(long id, int trackCount, long duration, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateStatisticsSql, new { trackCount, duration, id }, kind);
    }

    public Task<bool> UpdateGetMetaDataLastAttemptAsync(long id, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateMetadataAttemptSql, new { lastAttemptDate = _timeProvider.GetUtcNow().UtcDateTime, id }, kind);
    }

    public Task<bool> UpdateCompilationAsync(long id, bool isCompilation, long? artistId, ECompilationSource source, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateCompilationSql, new { isCompilation, artistId, compilationSource = (int)source, id }, kind);
    }

    public Task<bool> UpdateAlbumPathAsync(long id, string albumPath, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentException.ThrowIfNullOrEmpty(albumPath);

        return ExecuteUpdateAsync(UpdateAlbumPathSql, new { albumPath, id }, kind);
    }

    public Task<int> DeleteOrphansAsync(RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        return ExecuteNonQueryAsync(DeleteOrphansSql, null, kind);
    }

    public async Task UpdateLibraryCountersAsync(long albumId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(albumId);

        IDbConnection localConnection = ResolveConnection(kind);

        if (localConnection.State == ConnectionState.Closed)
            localConnection.Open();

        using IDbTransaction transaction = localConnection.BeginTransaction();

        try
        {
            AlbumOwners? owners = await localConnection.QuerySingleOrDefaultAsync<AlbumOwners>(new CommandDefinition(SelectAlbumOwnersSql, new { albumId }, transaction, cancellationToken: cancellationToken));

            if (owners?.ArtistId is long artistId)
                await LibraryCounterSql.UpdateArtistAsync(localConnection, artistId, transaction, cancellationToken);

            if (owners?.GenreId is long genreId)
                await LibraryCounterSql.UpdateGenreAlbumCountersAsync(localConnection, genreId, transaction, cancellationToken);

            transaction.Commit();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Counter update of album {AlbumId} failed, rolling back", albumId);
            transaction.Rollback();
            throw;
        }
    }


    public override string GetSelectQuery(string? whereParam = null)
    {
        string query = """
                SELECT albums.*,
                     genres.name AS genreName, genres.isFavorite AS isGenreFavorite,
                     artists.name AS artistName, artists.isFavorite AS isArtistFavorite, artists.musicBrainzID AS artistMusicBrainzID,
                     countries.code AS countryCode, countries.english AS countryName,
                     GROUP_CONCAT(DISTINCT tags.Name) AS TagsAsString
                     FROM albums 
                     LEFT JOIN genres ON genres.Id = albums.genreId                      
                     LEFT JOIN artists ON artists.Id = albums.artistId 
                     LEFT JOIN countries ON countries.Id = artists.countryId
                     LEFT JOIN albumTags ON albums.id = albumTags.albumId
                     LEFT JOIN tags ON albumTags.tagId = tags.id 
                """;

        if (!string.IsNullOrEmpty(whereParam))
            query += $" WHERE albums.{whereParam} = @{whereParam}";

        return query;
    }

    public override string GetDefaultGroupBy()
    {
        return DefaultGroupBy;
    }

    public override string GetTableName()
    {
        return "albums";
    }
}