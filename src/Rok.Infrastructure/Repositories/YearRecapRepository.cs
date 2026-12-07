using System.Text.Json;
using Microsoft.Extensions.Logging;
using Rok.Application.Features.Recap;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.Repositories.Json;

namespace Rok.Infrastructure.Repositories;

/// <summary>Dapper repository of <c>yearRecaps</c>, on the shared connection.</summary>
public class YearRecapRepository(IDbConnection connection, ILogger<YearRecapRepository> logger, TimeProvider timeProvider) : IYearRecapRepository
{
    private const string SelectSql = "SELECT schemaVersion AS SchemaVersion, payload AS Payload FROM yearRecaps WHERE year = @year";
    private const string SelectYearsSql = "SELECT year FROM yearRecaps ORDER BY year";
    private const string InsertSql = "INSERT OR IGNORE INTO yearRecaps(year, schemaVersion, payload, frozenAt) VALUES (@year, @schemaVersion, @payload, @frozenAt)";

    public async Task<YearRecapDto?> GetAsync(int year, CancellationToken cancellationToken = default)
    {
        StoredRecap? row = await connection.QueryFirstOrDefaultAsync<StoredRecap>(new CommandDefinition(SelectSql, new { year }, cancellationToken: cancellationToken));

        if (row is null)
            return null;

        if (row.SchemaVersion > YearRecapDto.CurrentSchemaVersion)
        {
            logger.LogWarning("Recap {Year} has schema version {Version}, newer than {Current}: unavailable", year, row.SchemaVersion, YearRecapDto.CurrentSchemaVersion);

            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(row.Payload, RecapJsonContext.Default.YearRecapDto);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Recap {Year} payload is unreadable: unavailable", year);

            return null;
        }
    }

    public async Task<IReadOnlyList<int>> GetFrozenYearsAsync(CancellationToken cancellationToken = default)
    {
        IEnumerable<int> years = await connection.QueryAsync<int>(new CommandDefinition(SelectYearsSql, cancellationToken: cancellationToken));

        return years.ToList();
    }

    public async Task<bool> TryInsertAsync(YearRecapDto recap, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recap);

        string payload = JsonSerializer.Serialize(recap, RecapJsonContext.Default.YearRecapDto);
        DateTime frozenAt = timeProvider.GetUtcNow().UtcDateTime;

        int inserted = await connection.ExecuteAsync(new CommandDefinition(InsertSql, new { year = recap.Year, schemaVersion = recap.SchemaVersion, payload, frozenAt }, cancellationToken: cancellationToken));

        return inserted > 0;
    }

    private sealed class StoredRecap
    {
        public int SchemaVersion { get; set; }

        public string Payload { get; set; } = string.Empty;
    }
}