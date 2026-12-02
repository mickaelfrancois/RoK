using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Interfaces.Entities;

namespace Rok.Infrastructure.Repositories;

public class ArtistRepository(IDbConnection connection, [FromKeyedServices("BackgroundConnection")] IDbConnection backgroundConnection, ILogger<ArtistRepository> logger, TimeProvider timeProvider)
    : GenericRepository<ArtistEntity>(connection, backgroundConnection, null, logger, timeProvider), IArtistRepository
{
    private const string UpdateFavoriteSql = "UPDATE artists SET isFavorite = @isFavorite WHERE Id = @id";
    private const string UpdateLastListenSql = "UPDATE artists SET listenCount = listenCount + 1, lastListen = @lastListen WHERE Id = @id";
    private const string ResetListenCountSql = "UPDATE artists SET listenCount = 0";
    private const string UpdateStatisticsSql = "UPDATE artists SET trackCount = @trackCount, totalDurationSeconds = @totalDurationSeconds, albumCount = @albumCount, bestOfCount = @bestOfCount, liveCount = @liveCount, compilationCount = @compilationCount, yearMini = @yearMini, yearMaxi = @yearMaxi WHERE id = @id";
    private const string UpdateMetadataAttemptSql = "UPDATE artists SET getMetaDataLastAttempt = @lastAttemptDate WHERE id = @id";
    private const string UpdateDominantColorSql = "UPDATE artists SET pictureDominantColor = @colorValue WHERE Id = @id";
    private const string DeleteOrphansSql = "DELETE FROM artists WHERE id NOT IN (SELECT DISTINCT artistId FROM tracks WHERE artistId IS NOT NULL)";
    private const string DefaultGroupBy = " GROUP BY artists.id ";

    protected override string NameCollation => " COLLATE NOCASE";

    public async Task<IEnumerable<IArtistEntity>> SearchAsync(string name, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        if (string.IsNullOrWhiteSpace(name))
            return [];

        name = $"%{name}%";
        string sql = GetSelectQuery() + " WHERE artists.name LIKE @name" + DefaultGroupBy;

        return await ExecuteQueryAsync(sql, kind, new { name });
    }

    public async Task<IEnumerable<IArtistEntity>> GetByGenreIdAsync(long genreId, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(genreId);

        string sql = GetSelectQuery() +
                     "WHERE artists.genreId = @genreId" + DefaultGroupBy;

        return await ExecuteQueryAsync(sql, kind, new { genreId });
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

    public Task<bool> UpdateStatisticsAsync(long id, int trackCount, long totalDurationSeconds, int albumCount, int bestOfCount, int liveCount, int compilationCount, int? yearMini, int? yearMaxi, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateStatisticsSql, new { trackCount, totalDurationSeconds, albumCount, bestOfCount, liveCount, compilationCount, yearMini, yearMaxi, id }, kind);
    }

    public Task<bool> UpdateGetMetaDataLastAttemptAsync(long id, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

        return ExecuteUpdateAsync(UpdateMetadataAttemptSql, new { lastAttemptDate = _timeProvider.GetUtcNow().UtcDateTime, id }, kind);
    }

    public Task<int> DeleteOrphansAsync(RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        return ExecuteNonQueryAsync(DeleteOrphansSql, null, kind);
    }



    public override string GetSelectQuery(string? whereParam = null)
    {
        string query = """
                SELECT artists.*,
                     genres.name AS genreName, genres.isFavorite AS isGenreFavorite, 
                     countries.code AS countryCode, countries.english AS countryName,
                     GROUP_CONCAT(DISTINCT tags.Name) AS TagsAsString
                     FROM artists 
                     LEFT JOIN genres ON genres.Id = artists.genreId 
                     LEFT JOIN countries ON countries.Id = artists.countryId 
                     LEFT JOIN artistTags ON artists.id = artistTags.artistId
                     LEFT JOIN tags ON artistTags.tagId = tags.id 
                """;

        if (!string.IsNullOrEmpty(whereParam))
            query += $" WHERE artists.{whereParam} = @{whereParam}";

        return query;
    }

    public override string GetDefaultGroupBy()
    {
        return DefaultGroupBy;
    }

    public override string GetTableName()
    {
        return "artists";
    }
}