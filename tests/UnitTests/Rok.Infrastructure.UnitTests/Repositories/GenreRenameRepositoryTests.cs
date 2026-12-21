using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class GenreRenameRepositoryTests
{
    private static GenreRenameRepository CreateRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, new PendingTagWriteRepository(fixture.Connection, NullLogger<PendingTagWriteRepository>.Instance), TimeProvider.System, NullLogger<GenreRenameRepository>.Instance);

    private static async Task<long> SeedPlaylistAsync(SqliteDatabaseFixture fixture, string name, string? groupsJson)
    {
        await fixture.Connection.ExecuteAsync(
            "INSERT INTO Playlists(name, picture, groupsJson, type, creatDate) VALUES (@name, '', @groupsJson, 0, @now)",
            new { name, groupsJson, now = DateTime.UtcNow });

        return await fixture.Connection.ExecuteScalarAsync<long>("SELECT last_insert_rowid()");
    }

    [Fact(DisplayName = "apply_rename_updates_name_criteria_and_pending_rows_in_one_transaction")]
    public async Task ApplyAsync_UpdatesNameCriteriaAndPendingRows()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreRenameRepository repo = CreateRepository(fixture);
        long criteriaId = await SeedPlaylistAsync(fixture, "Smart", "[{\"old\":1}]");
        long untouchedId = await SeedPlaylistAsync(fixture, "Smart2", "[{\"keep\":1}]");
        GenreRenameDbChange change = new(
            1,
            "Rock & Roll",
            [new PlaylistCriteriaChange(criteriaId, "[{\"new\":1}]")],
            [new PendingTagWrite(1, ETagWriteFields.Genre), new PendingTagWrite(2, ETagWriteFields.Genre)]);

        // Act
        await repo.ApplyAsync(change);

        // Assert
        Assert.Equal("Rock & Roll", await fixture.Connection.ExecuteScalarAsync<string>("SELECT name FROM genres WHERE id = 1"));
        Assert.Equal("Jazz", await fixture.Connection.ExecuteScalarAsync<string>("SELECT name FROM genres WHERE id = 2"));
        Assert.Equal("[{\"new\":1}]", await fixture.Connection.ExecuteScalarAsync<string>("SELECT groupsJson FROM playlists WHERE id = @criteriaId", new { criteriaId }));
        Assert.Equal("[{\"keep\":1}]", await fixture.Connection.ExecuteScalarAsync<string>("SELECT groupsJson FROM playlists WHERE id = @untouchedId", new { untouchedId }));
        Assert.Equal((long)ETagWriteFields.Genre, await fixture.Connection.ExecuteScalarAsync<long>("SELECT fields FROM pendingTagWrites WHERE trackId = 1"));
        Assert.Equal((long)ETagWriteFields.Genre, await fixture.Connection.ExecuteScalarAsync<long>("SELECT fields FROM pendingTagWrites WHERE trackId = 2"));
        Assert.Equal(2, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pendingTagWrites"));
    }

    [Fact(DisplayName = "apply_rename_keeps_the_genre_id_and_the_counters")]
    public async Task ApplyAsync_KeepsTheIdAndTheCounters()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreRenameRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE genres SET trackCount = 5, albumCount = 2 WHERE id = 1");

        // Act
        await repo.ApplyAsync(new GenreRenameDbChange(1, "Hard Rock", [], []));

        // Assert
        Assert.Equal(5, await fixture.Connection.ExecuteScalarAsync<int>("SELECT trackCount FROM genres WHERE id = 1"));
        Assert.Equal(2, await fixture.Connection.ExecuteScalarAsync<int>("SELECT albumCount FROM genres WHERE id = 1"));
        Assert.Equal(1, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM genres WHERE name = 'Hard Rock'"));
    }

    [Fact(DisplayName = "apply_rename_accepts_a_case_only_change_of_the_same_genre")]
    public async Task ApplyAsync_CaseOnlyChange_UpdatesTheSameRow()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreRenameRepository repo = CreateRepository(fixture);

        // Act
        await repo.ApplyAsync(new GenreRenameDbChange(1, "ROCK", [], []));

        // Assert
        Assert.Equal("ROCK", await fixture.Connection.ExecuteScalarAsync<string>("SELECT name FROM genres WHERE id = 1"));
    }

    [Fact(DisplayName = "apply_rename_rolls_back_everything_on_failure")]
    public async Task ApplyAsync_OnFailure_RollsBackEverything()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreRenameRepository repo = CreateRepository(fixture);
        long criteriaId = await SeedPlaylistAsync(fixture, "Smart", "[{\"old\":1}]");
        await fixture.Connection.ExecuteAsync("CREATE TRIGGER fail_pending BEFORE INSERT ON pendingTagWrites BEGIN SELECT RAISE(ABORT, 'boom'); END;");
        GenreRenameDbChange change = new(
            1,
            "Renamed",
            [new PlaylistCriteriaChange(criteriaId, "[{\"new\":1}]")],
            [new PendingTagWrite(1, ETagWriteFields.Genre)]);

        // Act
        await Assert.ThrowsAnyAsync<Exception>(() => repo.ApplyAsync(change));

        // Assert
        Assert.Equal("Rock", await fixture.Connection.ExecuteScalarAsync<string>("SELECT name FROM genres WHERE id = 1"));
        Assert.Equal("[{\"old\":1}]", await fixture.Connection.ExecuteScalarAsync<string>("SELECT groupsJson FROM playlists WHERE id = @criteriaId", new { criteriaId }));
        Assert.Equal(0, await fixture.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pendingTagWrites"));
    }

    [Fact(DisplayName = "apply_rename_fails_for_an_unknown_genre")]
    public async Task ApplyAsync_UnknownGenre_Throws()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreRenameRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.ApplyAsync(new GenreRenameDbChange(999, "Y", [], [])));
    }

    [Fact(DisplayName = "apply_rename_rejects_invalid_arguments")]
    public async Task ApplyAsync_InvalidArguments_Throw()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        GenreRenameRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.ApplyAsync(new GenreRenameDbChange(0, "Y", [], [])));
        await Assert.ThrowsAsync<ArgumentException>(() => repo.ApplyAsync(new GenreRenameDbChange(1, "  ", [], [])));
    }
}