using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.Repositories;

/// <summary>Recomputes the library counters on the background connection, used by the import thread.</summary>
public class LibraryCounterRepository([FromKeyedServices("BackgroundConnection")] IDbConnection connection, ILogger<LibraryCounterRepository> logger) : ILibraryCounterRepository
{
    /// <inheritdoc />
    public async Task<int> RecountAllAsync(CancellationToken cancellationToken = default)
    {
        if (connection.State == ConnectionState.Closed)
            connection.Open();

        using IDbTransaction transaction = connection.BeginTransaction();

        try
        {
            int corrected = await LibraryCounterSql.RecountAllAsync(connection, transaction, cancellationToken);

            transaction.Commit();

            return corrected;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Recount of the library counters failed, rolling back");
            transaction.Rollback();
            throw;
        }
    }
}