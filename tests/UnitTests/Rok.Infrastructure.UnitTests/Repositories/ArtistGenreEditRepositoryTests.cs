using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class ArtistGenreEditRepositoryTests
{
    private const long ArtistId = 1;
    private const long RockId = 1;
    private const long JazzId = 2;

    private static ArtistGenreEditRepository CreateRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, new PendingTagWriteRepository(fixture.Connection, NullLogger<PendingTagWriteRepository>.Instance), TimeProvider.System, NullLogger<ArtistGenreEditRepository>.Instance);

    private static async Task SeedAsync(SqliteDatabaseFixture fixture)
    {
        DateTime now = DateTime.UtcNow;

        await fixture.Connection.ExecuteAsync("UPDATE artists SET genreId = 1 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE tracks SET genreId = 1 WHERE id IN (1, 2, 3)");
        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (4, 'Various', 0, 1, 0, 1, 50, 0, 0, @now, 2, 1)", new { now });
        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, genreId)
            VALUES
            (5, 't5', 60, 1000, 128, '/f5', @now, 0, 0, 0, 0, @now, 2, 1, 1, 2),
            (6, 't6', 50, 1000, 128, '/f6', @now, 0, 0, 0, 0, @now, 4, 1, 1, 1)", new { now });
        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO ListeningEvents(trackId, artistId, albumId, genreId, playedAt, wasSkipped, durationPlayed, durationTotal)
            VALUES
            (1, 1, 1, 1, @now, 0, 180, 180),
            (5, 1, 2, 2, @now, 0, 60, 60),
            (3, 2, 2, 1, @now, 0, 240, 240)", new { now });
    }

    private static ArtistGenreDbChange BuildChange(long? newGenreId = JazzId, string? newGenreName = null, params PendingTagWrite[] pending)
    {
        PendingTagWrite[] writes = pending.Length > 0 ? pending : [new PendingTagWrite(1, ETagWriteFields.Genre), new PendingTagWrite(2, ETagWriteFields.Genre), new PendingTagWrite(6, ETagWriteFields.Genre)];

        return new ArtistGenreDbChange(ArtistId, RockId, newGenreId, newGenreName, writes);
    }

    private static Task<long?> TrackGenreAsync(SqliteDatabaseFixture fixture, long trackId) =>
        fixture.Connection.ExecuteScalarAsync<long?>("SELECT genreId FROM tracks WHERE id = @trackId", new { trackId });

    private static Task<long?> AlbumGenreAsync(SqliteDatabaseFixture fixture, long albumId) =>
        fixture.Connection.ExecuteScalarAsync<long?>("SELECT genreId FROM albums WHERE id = @albumId", new { albumId });

    [Fact(DisplayName = "apply_artist_genre_moves_only_the_tracks_of_the_artist_at_the_old_genre")]
    public async Task ApplyAsync_MovesOnlyTheTracksOfTheArtistAtTheOldGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act
        ArtistGenreApplied applied = await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(new ArtistGenreApplied(JazzId), applied);
        Assert.Equal(JazzId, await TrackGenreAsync(fixture, 1));
        Assert.Equal(JazzId, await TrackGenreAsync(fixture, 2));
        Assert.Equal(JazzId, await TrackGenreAsync(fixture, 6));
        Assert.Equal(JazzId, await TrackGenreAsync(fixture, 5));
        Assert.Equal(RockId, await TrackGenreAsync(fixture, 3));
        Assert.Equal(JazzId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM artists WHERE id = 1"));
    }

    [Fact(DisplayName = "apply_artist_genre_leaves_tracks_of_the_artist_at_another_genre_unchanged")]
    public async Task ApplyAsync_KeepsTracksOfTheArtistAtAnotherGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        await fixture.Connection.ExecuteAsync("INSERT INTO genres(id, name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate) VALUES (3, 'Blues', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)", new { now = DateTime.UtcNow });
        await fixture.Connection.ExecuteAsync("UPDATE tracks SET genreId = 3 WHERE id = 5");
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(3, await TrackGenreAsync(fixture, 5));
        Assert.Equal(RockId, await TrackGenreAsync(fixture, 3));
    }

    [Fact(DisplayName = "apply_artist_genre_creates_the_genre_and_recomputes_the_counters")]
    public async Task ApplyAsync_CreatesTheGenreAndRecomputesTheCounters()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act
        ArtistGenreApplied applied = await repo.ApplyAsync(BuildChange(newGenreId: null, newGenreName: "Fusion"));

        // Assert
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres WHERE name = 'Fusion'"));
        Assert.Equal(applied.GenreId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT id FROM genres WHERE name = 'Fusion'"));
        Assert.Equal(3, await fixture.Connection.ExecuteScalarAsync<int>("SELECT trackCount FROM genres WHERE id = @id", new { id = applied.GenreId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT artistCount FROM genres WHERE id = @id", new { id = applied.GenreId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT trackCount FROM genres WHERE id = @id", new { id = RockId }));
        Assert.Equal(applied.GenreId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM artists WHERE id = 1"));
    }

    [Fact(DisplayName = "apply_artist_genre_moves_the_albums_of_the_artist_but_not_compilations")]
    public async Task ApplyAsync_MovesAlbumsOfTheArtistButNotCompilations()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(JazzId, await AlbumGenreAsync(fixture, 1));
        Assert.Equal(JazzId, await AlbumGenreAsync(fixture, 2));
        Assert.Equal(RockId, await AlbumGenreAsync(fixture, 3));
        Assert.Equal(RockId, await AlbumGenreAsync(fixture, 4));
    }

    [Fact(DisplayName = "apply_artist_genre_stores_one_genre_pending_row_per_planned_track")]
    public async Task ApplyAsync_StoresThePendingRows()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        List<(long TrackId, long Fields)> rows = [.. (await fixture.Connection.QueryAsync<(long, long)>("SELECT trackId, fields FROM pendingTagWrites ORDER BY trackId"))];
        Assert.Equal(new[] { 1L, 2L, 6L }, rows.Select(r => r.TrackId).ToArray());
        Assert.All(rows, r => Assert.Equal((long)ETagWriteFields.Genre, r.Fields));
    }

    [Fact(DisplayName = "apply_artist_genre_moves_the_listening_events_of_the_moved_tracks")]
    public async Task ApplyAsync_MovesTheListeningEvents()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(JazzId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM ListeningEvents WHERE trackId = 1"));
        Assert.Equal(JazzId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM ListeningEvents WHERE trackId = 5"));
        Assert.Equal(RockId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM ListeningEvents WHERE trackId = 3"));
    }

    [Fact(DisplayName = "apply_artist_genre_rolls_back_everything_on_failure")]
    public async Task ApplyAsync_RollsBackEverythingOnFailure()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);
        ArtistGenreDbChange change = BuildChange(newGenreId: null, newGenreName: "Ghost Genre", pending: [new PendingTagWrite(1, ETagWriteFields.Genre), new PendingTagWrite(9999, ETagWriteFields.Genre)]);

        // Act
        await Assert.ThrowsAnyAsync<Exception>(() => repo.ApplyAsync(change));

        // Assert
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres WHERE name = 'Ghost Genre'"));
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pendingTagWrites"));
        Assert.Equal(RockId, await TrackGenreAsync(fixture, 1));
        Assert.Equal(RockId, await AlbumGenreAsync(fixture, 1));
        Assert.Equal(RockId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM artists WHERE id = 1"));
        Assert.Equal(RockId, await fixture.Connection.ExecuteScalarAsync<long>("SELECT genreId FROM ListeningEvents WHERE trackId = 1"));
    }

    [Fact(DisplayName = "apply_artist_genre_of_an_unknown_artist_creates_nothing")]
    public async Task ApplyAsync_UnknownArtist_CreatesNothing()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        ArtistGenreEditRepository repo = CreateRepository(fixture);
        ArtistGenreDbChange change = BuildChange(newGenreId: null, newGenreName: "Ghost Genre", pending: []) with { ArtistId = 999 };

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ApplyAsync(change));

        // Assert
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres WHERE name = 'Ghost Genre'"));
    }

    [Fact(DisplayName = "apply_artist_genre_rejects_an_invalid_change")]
    public async Task ApplyAsync_InvalidChange_Throws()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        ArtistGenreEditRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => repo.ApplyAsync(null!));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.ApplyAsync(BuildChange() with { ArtistId = 0 }));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.ApplyAsync(BuildChange(newGenreId: null, newGenreName: " ")));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repo.ApplyAsync(BuildChange(newGenreId: null)));
    }
}