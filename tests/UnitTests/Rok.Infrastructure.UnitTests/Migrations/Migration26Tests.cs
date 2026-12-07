using Dapper;
using Rok.Infrastructure.Migration;

namespace Rok.Infrastructure.UnitTests.Migrations;

public class Migration26Tests
{
    [Fact(DisplayName = "migration_26_creates_year_recaps")]
    public void Migration26_CreatesYearRecapsTable()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();

        // Act
        var columns = fixture.Connection
            .Query<(string Name, string Type, int Required, int PrimaryKey)>("SELECT name, type, \"notnull\", pk FROM pragma_table_info('yearRecaps') ORDER BY cid")
            .ToList();

        // Assert
        Assert.Equal(4, columns.Count);
        Assert.Equal(("year", "INTEGER", 1, 1), columns[0]);
        Assert.Equal(("schemaVersion", "INTEGER", 1, 0), columns[1]);
        Assert.Equal(("payload", "TEXT", 1, 0), columns[2]);
        Assert.Equal(("frozenAt", "DATETIME", 1, 0), columns[3]);
    }

    [Fact(DisplayName = "migration_26_starts_with_an_empty_table")]
    public void Migration26_NewTable_IsEmpty()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();

        // Act
        int rows = fixture.Connection.ExecuteScalar<int>("SELECT COUNT(*) FROM yearRecaps");

        // Assert
        Assert.Equal(0, rows);
    }

    [Fact(DisplayName = "migration_26_targets_version_26")]
    public void Migration26_TargetVersion_Is26()
    {
        // Act
        var version = new Migration26().TargetVersion;

        // Assert
        Assert.Equal(26, version);
    }
}