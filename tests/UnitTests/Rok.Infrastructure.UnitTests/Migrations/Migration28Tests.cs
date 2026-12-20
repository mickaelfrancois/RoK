using Dapper;
using Rok.Infrastructure.Migration;

namespace Rok.Infrastructure.UnitTests.Migrations;

public class Migration28Tests
{
    [Fact(DisplayName = "migration_28_renames_soundcloud_column_and_keeps_value")]
    public void Migration28_RenamesColumn_KeepsValue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        fixture.Connection.Execute("ALTER TABLE artists RENAME COLUMN soundcloudUrl TO soundcloundUrl");
        fixture.Connection.Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, soundcloundUrl, creatDate) VALUES (900, 'Typo Artist', 0, 0, 0, 0, 0, 0, 0, 0, 0, 'https://soundcloud.com/typo', '2024-01-01')");

        // Act
        new Migration28().Apply(fixture.Connection);

        // Assert
        var columns = fixture.Connection.Query<string>("SELECT name FROM pragma_table_info('artists')").ToList();
        Assert.Contains("soundcloudUrl", columns);
        Assert.DoesNotContain("soundcloundUrl", columns);
        Assert.Equal("https://soundcloud.com/typo", fixture.Connection.ExecuteScalar<string>("SELECT soundcloudUrl FROM Artists WHERE id = 900"));
    }

    [Fact(DisplayName = "migration_28_targets_version_28")]
    public void Migration28_TargetVersion_Is28()
    {
        // Act
        var version = new Migration28().TargetVersion;

        // Assert
        Assert.Equal(28, version);
    }
}
