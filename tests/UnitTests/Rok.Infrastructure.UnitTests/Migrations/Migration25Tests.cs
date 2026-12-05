using Dapper;
using Rok.Infrastructure.Migration;

namespace Rok.Infrastructure.UnitTests.Migrations;

public class Migration25Tests
{
    [Fact(DisplayName = "migration_25_recounts_the_drifted_counters")]
    public void Migration25_Apply_RecountsDriftedCounters()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        fixture.Connection.Execute("INSERT INTO Genres(id, name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate) VALUES (9400, 'Genre', 0, 0, 0, 0, 0, 0, 0, 0, 0, '2020-01-01')");
        fixture.Connection.Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate, genreId) VALUES (9400, 'Artist', 0, 0, 0, 1, 0, 0, 0, 0, 0, '2020-01-01', 9400)");
        fixture.Connection.Execute("INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId) VALUES (9400, 'Compilation', 0, 1, 0, 0, 0, 0, 0, '2020-01-01', NULL, 9400)");
        fixture.Connection.Execute("INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, genreId) VALUES (9400, 'a', 239, 1, 1, '/m/9400.mp3', '2020-01-01', 0, 0, 0, 0, '2020-01-01', 9400, 9400, 9400)");

        // Act
        new Migration25().Apply(fixture.Connection);

        // Assert
        var artist = fixture.Connection.QuerySingle<(long Tracks, long Duration, long Compilations)>("SELECT trackCount, totalDurationSeconds, compilationCount FROM Artists WHERE id = 9400");
        var album = fixture.Connection.QuerySingle<(long Tracks, long Duration)>("SELECT trackCount, duration FROM Albums WHERE id = 9400");
        var genre = fixture.Connection.QuerySingle<(long Tracks, long Artists, long Compilations)>("SELECT trackCount, artistCount, compilationCount FROM Genres WHERE id = 9400");
        Assert.Equal((1L, 239L, 0L), artist);
        Assert.Equal((1L, 239L), album);
        Assert.Equal((1L, 1L, 1L), genre);
    }

    [Fact(DisplayName = "migration_25_targets_version_25")]
    public void Migration25_TargetVersion_Is25()
    {
        // Act
        var version = new Migration25().TargetVersion;

        // Assert
        Assert.Equal(25, version);
    }
}