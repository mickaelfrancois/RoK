using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Infrastructure.Repositories;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class LibraryCounterRepositoryTests
{
    private const string Now = "2026-12-05";

    private const string AlbumCountersSql = "SELECT id, trackCount, duration FROM albums ORDER BY id";
    private const string ArtistCountersSql = "SELECT id, trackCount, totalDurationSeconds, albumCount, bestofCount, liveCount, compilationCount, yearMini, yearMaxi FROM artists ORDER BY id";
    private const string GenreCountersSql = "SELECT id, trackCount, totalDurationSeconds, artistCount, albumCount, bestofCount, liveCount, compilationCount FROM genres ORDER BY id";

    private static LibraryCounterRepository CreateRepository(SqliteDatabaseFixture fixture) => new(fixture.Connection, NullLogger<LibraryCounterRepository>.Instance);

    private static void Execute(SqliteDatabaseFixture fixture, string sql, object? param = null) => fixture.Connection.Execute(sql, param);

    private static void AddGenre(SqliteDatabaseFixture fixture, long id)
    {
        Execute(fixture, "INSERT INTO Genres(id, name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate) VALUES (@id, @name, 0, 0, 0, 0, 0, 0, 0, 0, 0, @Now)", new { id, name = "Genre " + id, Now });
    }

    private static void AddArtist(SqliteDatabaseFixture fixture, long id, long genreId)
    {
        Execute(fixture, "INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate, genreId) VALUES (@id, @name, 0, 0, 0, 0, 0, 0, 0, 0, 0, @Now, @genreId)", new { id, name = "Artist " + id, Now, genreId });
    }

    private static void AddAlbum(SqliteDatabaseFixture fixture, long id, long? artistId, long genreId, int? year, bool isLive = false, bool isBestof = false, bool isCompilation = false)
    {
        Execute(fixture, "INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId, year) VALUES (@id, @name, @isLive, @isCompilation, @isBestof, 0, 0, 0, 0, @Now, @artistId, @genreId, @year)", new { id, name = "Album " + id, isLive, isCompilation, isBestof, Now, artistId, genreId, year });
    }

    private static void AddTrack(SqliteDatabaseFixture fixture, long id, long albumId, long artistId, long genreId, long duration)
    {
        Execute(fixture, "INSERT INTO Tracks(id, title, duration, size, bitrate, sampleRate, bitsPerSample, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, genreId) VALUES (@id, @title, @duration, 1000, 320, 44100, 16, @file, @Now, 0, 0, 0, 0, @Now, @albumId, @artistId, 1, @genreId)", new { id, title = "Track " + id, duration, file = $"D:\\Music\\{id}.mp3", Now, albumId, artistId, genreId });
    }

    private static void SeedLibrary(SqliteDatabaseFixture fixture)
    {
        AddGenre(fixture, 7001);
        AddGenre(fixture, 7002);
        AddArtist(fixture, 7001, 7001);
        AddArtist(fixture, 7002, 7001);
        AddArtist(fixture, 7003, 7002);

        AddAlbum(fixture, 7001, 7001, 7001, 1991);
        AddAlbum(fixture, 7002, 7001, 7001, 2005);
        AddAlbum(fixture, 7003, 7001, 7001, 2019, isLive: true);
        AddAlbum(fixture, 7004, 7001, 7001, 1985, isBestof: true);
        AddAlbum(fixture, 7005, 7001, 7002, 1970, isCompilation: true);
        AddAlbum(fixture, 7006, null, 7002, 2000, isCompilation: true);

        AddTrack(fixture, 7001, 7001, 7001, 7001, 100);
        AddTrack(fixture, 7002, 7001, 7001, 7001, 200);
        AddTrack(fixture, 7003, 7002, 7001, 7001, 300);
        AddTrack(fixture, 7004, 7003, 7001, 7001, 400);
        AddTrack(fixture, 7005, 7006, 7002, 7002, 500);
    }

    private static void ApplyPerEntityRules(SqliteDatabaseFixture fixture)
    {
        foreach (long albumId in fixture.Connection.Query<long>("SELECT id FROM albums").ToList())
            Execute(fixture, LibraryCounterSql.UpdateAlbumSql, new { albumId });

        foreach (long artistId in fixture.Connection.Query<long>("SELECT id FROM artists").ToList())
            Execute(fixture, LibraryCounterSql.UpdateArtistSql, new { artistId });

        foreach (long genreId in fixture.Connection.Query<long>("SELECT id FROM genres").ToList())
        {
            Execute(fixture, LibraryCounterSql.UpdateGenreTrackCountersSql, new { genreId });
            Execute(fixture, LibraryCounterSql.UpdateGenreArtistCountSql, new { genreId });
            Execute(fixture, LibraryCounterSql.UpdateGenreAlbumCountersSql, new { genreId });
        }
    }

    private static void CorruptEveryCounter(SqliteDatabaseFixture fixture)
    {
        Execute(fixture, "UPDATE albums SET trackCount = 99, duration = 99");
        Execute(fixture, "UPDATE artists SET trackCount = 99, totalDurationSeconds = 99, albumCount = 99, bestofCount = 99, liveCount = 99, compilationCount = 99, yearMini = 1, yearMaxi = 1");
        Execute(fixture, "UPDATE genres SET trackCount = 99, totalDurationSeconds = 99, artistCount = 99, albumCount = 99, bestofCount = 99, liveCount = 99, compilationCount = 99");
    }

    private static List<string> Snapshot(SqliteDatabaseFixture fixture)
    {
        return [.. new[] { AlbumCountersSql, ArtistCountersSql, GenreCountersSql }
            .SelectMany(sql => fixture.Connection.Query(sql).Select(row => string.Join('|', ((IDictionary<string, object?>)row).Values)))];
    }

    [Fact(DisplayName = "recount_all_restores_every_counter_as_the_per_entity_rules_compute_it")]
    public async Task RecountAllAsync_CorruptedCounters_MatchPerEntityRules()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        SeedLibrary(fixture);
        ApplyPerEntityRules(fixture);
        List<string> expected = Snapshot(fixture);
        CorruptEveryCounter(fixture);

        // Act
        await CreateRepository(fixture).RecountAllAsync();

        // Assert
        Assert.Equal(expected, Snapshot(fixture));
    }

    [Fact(DisplayName = "recount_all_counts_albums_per_type_and_keeps_the_studio_year_range")]
    public async Task RecountAllAsync_Artist_CountsAlbumsPerTypeAndStudioYears()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        SeedLibrary(fixture);

        // Act
        await CreateRepository(fixture).RecountAllAsync();

        // Assert
        var artist = fixture.Connection.QuerySingle<(long Tracks, long Duration, long Albums, long Bestof, long Live, long Compilations, long? YearMini, long? YearMaxi)>(
            "SELECT trackCount, totalDurationSeconds, albumCount, bestofCount, liveCount, compilationCount, yearMini, yearMaxi FROM artists WHERE id = 7001");
        Assert.Equal((4L, 1000L, 2L, 1L, 1L, 1L, (long?)1991, (long?)2005), artist);
    }

    [Fact(DisplayName = "recount_all_does_not_count_a_genre_artist_without_tracks")]
    public async Task RecountAllAsync_Genre_IgnoresArtistWithoutTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        SeedLibrary(fixture);

        // Act
        await CreateRepository(fixture).RecountAllAsync();

        // Assert
        var genre = fixture.Connection.QuerySingle<(long Tracks, long Artists, long Albums, long Compilations)>(
            "SELECT trackCount, artistCount, albumCount, compilationCount FROM genres WHERE id = 7002");
        Assert.Equal((1L, 0L, 0L, 2L), genre);
    }

    [Fact(DisplayName = "recount_all_writes_nothing_when_every_counter_is_already_right")]
    public async Task RecountAllAsync_CountersAlreadyRight_CorrectsNothing()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        SeedLibrary(fixture);
        LibraryCounterRepository repository = CreateRepository(fixture);
        await repository.RecountAllAsync();

        // Act
        int corrected = await repository.RecountAllAsync();

        // Assert
        Assert.Equal(0, corrected);
    }
}