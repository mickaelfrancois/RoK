using System.Diagnostics;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.Repositories;
using Xunit.Abstractions;

namespace Rok.Infrastructure.UnitTests.Perf;

internal sealed class ProductionDatabaseFactAttribute : FactAttribute
{
    public ProductionDatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(YearRecapPerformanceTests.OptInVariable) != "1")
            Skip = $"Opt-in performance test: set {YearRecapPerformanceTests.OptInVariable}=1 to run it.";
        else if (!File.Exists(YearRecapPerformanceTests.DatabasePath))
            Skip = "The production database is not available on this machine.";
    }
}

/// <summary>
/// Measures the full computation of a year (reads + builder) on the production database, opened read-only with
/// <c>immutable=1</c>: no migration, no write, no -wal/-shm file. Opt-in: skipped unless <c>ROK_PERF_TESTS=1</c> is set and the file exists.
/// </summary>
public class YearRecapPerformanceTests(ITestOutputHelper output)
{
    internal static readonly string DatabasePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Packages",
        "Rokapp.Rokmusicplayer_k3w9s3grwk0dt",
        "LocalState",
        "database.sqlite");

    internal const string OptInVariable = "ROK_PERF_TESTS";

    private const int BudgetMilliseconds = 500;

    [ProductionDatabaseFact(DisplayName = "full_year_recap_computation_on_the_production_database_stays_under_500_ms")]
    [Trait("Category", "Perf")]
    public async Task ComposeAsync_ProductionDatabase_StaysUnderBudget()
    {
        // Arrange
        SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
        string uri = "file:///" + DatabasePath.Replace('\\', '/') + "?immutable=1";
        using SqliteConnection connection = new($"Data Source={uri}");
        connection.Open();

        FakeTimeProvider time = new(new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"));
        ListeningEventRepository events = new(connection, connection, NullLogger<ListeningEventRepository>.Instance, time);

        Mock<IYearRecapRepository> recaps = new();
        recaps.Setup(r => r.GetFrozenYearsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        YearRecapComposer composer = new(events, recaps.Object, time);
        RecapPeriod period = composer.GetPeriod(2026) ?? throw new InvalidOperationException("2026 must have a final period in January 2027.");

        // Act
        Stopwatch cold = Stopwatch.StartNew();
        YearRecapDto first = await composer.ComposeAsync(2026, period);
        cold.Stop();

        Stopwatch warm = Stopwatch.StartNew();
        YearRecapDto second = await composer.ComposeAsync(2026, period);
        warm.Stop();

        output.WriteLine($"Listens counted in 2026: {first.Totals.Listens}");
        output.WriteLine($"Cold run (JIT included): {cold.ElapsedMilliseconds} ms");
        output.WriteLine($"Warm run: {warm.ElapsedMilliseconds} ms");

        // Assert
        Assert.Equal(first.Totals.Listens, second.Totals.Listens);
        Assert.True(warm.ElapsedMilliseconds < BudgetMilliseconds, $"The warm run took {warm.ElapsedMilliseconds} ms (budget {BudgetMilliseconds} ms).");
    }
}