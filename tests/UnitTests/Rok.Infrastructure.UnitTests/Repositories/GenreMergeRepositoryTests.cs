using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories;
using Rok.Infrastructure.Repositories.Sql;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class GenreMergeRepositoryTests
{
    private const long TargetId = 1;
    private const long SourceId = 2;

    private static readonly DateTime TargetLastListen = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SourceLastListen = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    private static GenreMergeRepository CreateRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, new PendingTagWriteRepository(fixture.Connection, NullLogger<PendingTagWriteRepository>.Instance), NullLogger<GenreMergeRepository>.Instance);

    private static async Task SeedAsync(SqliteDatabaseFixture fixture)
    {
        DateTime now = DateTime.UtcNow;

        await fixture.Connection.ExecuteAsync("UPDATE tracks SET genreId = 1 WHERE id IN (1, 2); UPDATE tracks SET genreId = 2 WHERE id = 3");
        await fixture.Connection.ExecuteAsync("UPDATE artists SET genreId = 1 WHERE id = 1; UPDATE artists SET genreId = 2 WHERE id = 2");
        await fixture.Connection.ExecuteAsync(
            "UPDATE genres SET isFavorite = 0, listenCount = 3, lastListen = @TargetLastListen WHERE id = 1; UPDATE genres SET isFavorite = 1, listenCount = 4, lastListen = @SourceLastListen WHERE id = 2",
            new { TargetLastListen, SourceLastListen });
        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO ListeningEvents(trackId, artistId, albumId, genreId, playedAt, wasSkipped, durationPlayed, durationTotal)
            VALUES
            (1, 1, 1, 1, @now, 0, 100, 100),
            (3, 2, 2, 2, @now, 0, 50, 50)", new { now });
    }

    private static Task SeedPresetAsync(SqliteDatabaseFixture fixture, long scopeId, double band0, EqualizerScope scope = EqualizerScope.Genre)
    {
        return fixture.Connection.ExecuteAsync(
            "INSERT INTO EqualizerPreset(Scope, ScopeId, Band0) VALUES (@scope, @scopeId, @band0)",
            new { scope = scope.ToString(), scopeId, band0 });
    }

    private static Task<long> SeedPlaylistAsync(SqliteDatabaseFixture fixture, string name, string groupsJson)
    {
        return fixture.Connection.ExecuteScalarAsync<long>(
            "INSERT INTO Playlists(name, picture, groupsJson, type, creatDate) VALUES (@name, '', @groupsJson, 0, @now); SELECT last_insert_rowid()",
            new { name, groupsJson, now = DateTime.UtcNow });
    }

    private static GenreMergeDbChange BuildChange(IReadOnlyList<PlaylistCriteriaChange>? criteria = null, IReadOnlyList<PendingTagWrite>? pending = null)
    {
        return new GenreMergeDbChange(SourceId, TargetId, criteria ?? [], pending ?? []);
    }

    [Fact(DisplayName = "apply_merge_moves_tracks_albums_artists_and_events_to_the_target")]
    public async Task ApplyAsync_MovesEverythingToTheTarget()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM tracks WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(3, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM tracks WHERE genreId = @TargetId", new { TargetId }));
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM albums WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(3, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM albums WHERE genreId = @TargetId", new { TargetId }));
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM artists WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(2, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM artists WHERE genreId = @TargetId", new { TargetId }));
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ListeningEvents WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(2, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ListeningEvents WHERE genreId = @TargetId", new { TargetId }));
    }

    [Fact(DisplayName = "apply_merge_folds_favorite_listen_count_and_last_listen_into_the_target")]
    public async Task ApplyAsync_FoldsFavoriteListenCountAndLastListen()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT isFavorite FROM genres WHERE id = @TargetId", new { TargetId }));
        Assert.Equal(7, await fixture.Connection.ExecuteScalarAsync<int>("SELECT listenCount FROM genres WHERE id = @TargetId", new { TargetId }));
        Assert.Equal(SourceLastListen, await fixture.Connection.ExecuteScalarAsync<DateTime>("SELECT lastListen FROM genres WHERE id = @TargetId", new { TargetId }));
    }

    [Fact(DisplayName = "apply_merge_deletes_the_source_genre_and_leaves_the_others")]
    public async Task ApplyAsync_DeletesTheSourceGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres WHERE id = @SourceId", new { SourceId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres"));
    }

    [Fact(DisplayName = "apply_merge_recomputes_the_target_counters_like_a_global_recount")]
    public async Task ApplyAsync_TargetCounters_MatchTheGlobalRecount()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        string columns = "trackCount, totalDurationSeconds, artistCount, albumCount, bestofCount, liveCount, compilationCount";
        string after = await fixture.Connection.ExecuteScalarAsync<string>($"SELECT printf('%d|%d|%d|%d|%d|%d|%d', {columns}) FROM genres WHERE id = @TargetId", new { TargetId }) ?? string.Empty;
        await fixture.Connection.ExecuteAsync(LibraryCounterSql.RecountAllGenresSql);
        string recounted = await fixture.Connection.ExecuteScalarAsync<string>($"SELECT printf('%d|%d|%d|%d|%d|%d|%d', {columns}) FROM genres WHERE id = @TargetId", new { TargetId }) ?? string.Empty;
        Assert.Equal("3|620|2|3|0|0|0", after);
        Assert.Equal(recounted, after);
    }

    [Fact(DisplayName = "apply_merge_moves_the_source_preset_when_the_target_has_none")]
    public async Task ApplyAsync_MovesTheSourcePreset_WhenTheTargetHasNone()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        await SeedPresetAsync(fixture, SourceId, 2);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(2, await fixture.Connection.ExecuteScalarAsync<double>("SELECT Band0 FROM EqualizerPreset WHERE Scope = 'Genre' AND ScopeId = @TargetId", new { TargetId }));
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EqualizerPreset WHERE Scope = 'Genre' AND ScopeId = @SourceId", new { SourceId }));
    }

    [Fact(DisplayName = "apply_merge_keeps_the_target_preset_and_drops_the_source_one")]
    public async Task ApplyAsync_KeepsTheTargetPresetAndDropsTheSourceOne()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        await SeedPresetAsync(fixture, TargetId, 1);
        await SeedPresetAsync(fixture, SourceId, 2);
        await SeedPresetAsync(fixture, SourceId, 9, EqualizerScope.Artist);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(BuildChange());

        // Assert
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<double>("SELECT Band0 FROM EqualizerPreset WHERE Scope = 'Genre' AND ScopeId = @TargetId", new { TargetId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EqualizerPreset WHERE Scope = 'Genre'"));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EqualizerPreset WHERE Scope = 'Artist'"));
    }

    [Fact(DisplayName = "apply_merge_stores_the_criteria_and_the_pending_rows")]
    public async Task ApplyAsync_StoresCriteriaAndPendingRows()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        GenreMergeRepository repo = CreateRepository(fixture);
        long criteriaId = await SeedPlaylistAsync(fixture, "Smart", "[{\"old\":1}]");
        long untouchedId = await SeedPlaylistAsync(fixture, "Smart2", "[{\"keep\":1}]");
        GenreMergeDbChange change = BuildChange([new PlaylistCriteriaChange(criteriaId, "[{\"new\":1}]")], [new PendingTagWrite(3, ETagWriteFields.Genre)]);

        // Act
        await repo.ApplyAsync(change);

        // Assert
        Assert.Equal("[{\"new\":1}]", await fixture.Connection.ExecuteScalarAsync<string>("SELECT groupsJson FROM playlists WHERE id = @criteriaId", new { criteriaId }));
        Assert.Equal("[{\"keep\":1}]", await fixture.Connection.ExecuteScalarAsync<string>("SELECT groupsJson FROM playlists WHERE id = @untouchedId", new { untouchedId }));
        Assert.Equal((long)ETagWriteFields.Genre, await fixture.Connection.ExecuteScalarAsync<long>("SELECT fields FROM pendingTagWrites WHERE trackId = 3"));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pendingTagWrites"));
    }

    [Fact(DisplayName = "apply_merge_rolls_back_everything_on_failure")]
    public async Task ApplyAsync_OnFailure_RollsBackEverything()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        await SeedPresetAsync(fixture, SourceId, 2);
        GenreMergeRepository repo = CreateRepository(fixture);
        long criteriaId = await SeedPlaylistAsync(fixture, "Smart", "[{\"old\":1}]");
        await fixture.Connection.ExecuteAsync("CREATE TRIGGER fail_pending BEFORE INSERT ON pendingTagWrites BEGIN SELECT RAISE(ABORT, 'boom'); END;");
        GenreMergeDbChange change = BuildChange([new PlaylistCriteriaChange(criteriaId, "[{\"new\":1}]")], [new PendingTagWrite(3, ETagWriteFields.Genre)]);

        // Act
        await Assert.ThrowsAnyAsync<Exception>(() => repo.ApplyAsync(change));

        // Assert
        Assert.Equal(2, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres"));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM tracks WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM albums WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ListeningEvents WHERE genreId = @SourceId", new { SourceId }));
        Assert.Equal(3, await fixture.Connection.ExecuteScalarAsync<int>("SELECT listenCount FROM genres WHERE id = @TargetId", new { TargetId }));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EqualizerPreset WHERE Scope = 'Genre' AND ScopeId = @SourceId", new { SourceId }));
        Assert.Equal("[{\"old\":1}]", await fixture.Connection.ExecuteScalarAsync<string>("SELECT groupsJson FROM playlists WHERE id = @criteriaId", new { criteriaId }));
    }

    [Fact(DisplayName = "apply_merge_fails_for_an_unknown_target_and_changes_nothing")]
    public async Task ApplyAsync_UnknownTarget_ThrowsAndKeepsTheSource()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await SeedAsync(fixture);
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ApplyAsync(new GenreMergeDbChange(SourceId, 999, [], [])));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres WHERE id = @SourceId", new { SourceId }));
    }

    [Fact(DisplayName = "apply_merge_rejects_invalid_arguments")]
    public async Task ApplyAsync_InvalidArguments_Throw()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreMergeRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.ApplyAsync(new GenreMergeDbChange(0, 1, [], [])));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.ApplyAsync(new GenreMergeDbChange(1, 0, [], [])));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.ApplyAsync(new GenreMergeDbChange(1, 1, [], [])));
    }
}