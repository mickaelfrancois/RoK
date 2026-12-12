using Dapper;
using Rok.Infrastructure.Migration;

namespace Rok.Infrastructure.UnitTests.Migrations;

public class Migration27Tests
{
    [Fact(DisplayName = "migration_27_creates_scrobble_queue_and_index")]
    public void Migration27_CreatesScrobbleQueueAndIndex()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();

        // Act
        var columns = fixture.Connection
            .Query<string>("SELECT name FROM pragma_table_info('scrobbleQueue') ORDER BY cid")
            .ToList();
        int indexes = fixture.Connection.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'idx_scrobbleQueue_service_startedAtUnix'");

        // Assert
        Assert.Equal(
            ["id", "service", "artist", "title", "album", "albumArtist", "trackNumber", "durationSeconds", "startedAtUnix", "attempts", "createdAtUnix"],
            columns);
        Assert.Equal(1, indexes);
    }

    [Fact(DisplayName = "migration_27_unique_constraint_rejects_duplicate_listen")]
    public void Migration27_DuplicateListen_ViolatesUniqueConstraint()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        const string insert = "INSERT INTO scrobbleQueue (service, artist, title, durationSeconds, startedAtUnix, createdAtUnix) VALUES (1, 'A', 'T', 200, 1000, 1000)";
        fixture.Connection.Execute(insert);

        // Act
        var exception = Record.Exception(() => fixture.Connection.Execute(insert));

        // Assert
        Assert.NotNull(exception);
    }

    [Fact(DisplayName = "migration_27_targets_version_27")]
    public void Migration27_TargetVersion_Is27()
    {
        // Act
        var version = new Migration27().TargetVersion;

        // Assert
        Assert.Equal(27, version);
    }
}