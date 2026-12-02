using CleanArch.DevKit.Mediator.Results;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Entities;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class PlaylistTrackRepositoryTests
{
    private static PlaylistTrackRepository CreateRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, fixture.Connection, NullLogger<PlaylistTrackRepository>.Instance, TimeProvider.System);

    private static async Task<long> SeedPlaylistAsync(SqliteDatabaseFixture fixture)
    {
        await fixture.Connection.ExecuteAsync(
            "INSERT INTO Playlists(name, type, creatDate) VALUES ('P', 0, @now)",
            new { now = DateTime.UtcNow });
        return await fixture.Connection.ExecuteScalarAsync<long>("SELECT last_insert_rowid()");
    }

    [Fact(DisplayName = "Add should insert a playlist track row")]
    public async Task Add_ShouldInsertPlaylistTrackRow()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);

        // Act
        long rowsAffected = await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1, Position = 0 });

        // Assert
        Assert.Equal(1, rowsAffected);
        int count = await fixture.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM playlisttracks WHERE playlistid = @playlistId AND trackid = 1",
            new { playlistId });
        Assert.Equal(1, count);
    }

    [Fact(DisplayName = "GetAsync by playlist and track id should return link row id")]
    public async Task GetAsync_ByPlaylistAndTrackId_ShouldReturnLinkRowId()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 2, Position = 0 });

        // Act
        long id = await repo.GetAsync(playlistId, 2);

        // Assert
        Assert.True(id > 0);
    }

    [Fact(DisplayName = "GetAsync by playlist and track id should return zero when not linked")]
    public async Task GetAsync_ByPlaylistAndTrackId_ShouldReturnZero_WhenNotLinked()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);

        // Act
        long id = await repo.GetAsync(playlistId, 999);

        // Assert
        Assert.Equal(0, id);
    }

    [Fact(DisplayName = "GetAsync by playlist should return every linked track for playlist")]
    public async Task GetAsync_ByPlaylist_ShouldReturnEveryLinkedTrack_ForPlaylist()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1, Position = 0 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 2, Position = 1 });

        // Act
        List<PlaylistTrackEntity> result = (await repo.GetAsync(playlistId)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact(DisplayName = "UpdatePosition should persist new position for a track link")]
    public async Task UpdatePosition_ShouldPersistNewPosition_ForTrackLink()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1, Position = 0 });
        long linkId = await repo.GetAsync(playlistId, 1);

        // Act
        long ok = await repo.UpdatePositionAsync(linkId, 9);

        // Assert
        Assert.Equal(1, ok);
        int position = await fixture.Connection.ExecuteScalarAsync<int>(
            "SELECT position FROM playlisttracks WHERE id = @id", new { id = linkId });
        Assert.Equal(9, position);
    }

    [Fact(DisplayName = "Delete by playlist id should remove every track from that playlist only")]
    public async Task Delete_ByPlaylistId_ShouldRemoveEveryTrack_FromThatPlaylistOnly()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistA = await SeedPlaylistAsync(fixture);
        long playlistB = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistA, TrackId = 1 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistA, TrackId = 2 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistB, TrackId = 1 });

        // Act
        long deleted = await repo.DeleteAsync(playlistA);

        // Assert
        Assert.Equal(2, deleted);
        Assert.Empty(await repo.GetAsync(playlistA));
        Assert.Single(await repo.GetAsync(playlistB));
    }

    [Fact(DisplayName = "Delete by playlist and track id should remove a single link")]
    public async Task Delete_ByPlaylistAndTrackId_ShouldRemoveSingleLink()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 2 });

        // Act
        long deleted = await repo.DeleteAsync(playlistId, 1);

        // Assert
        Assert.Equal(1, deleted);
        Assert.Single(await repo.GetAsync(playlistId));
    }

    private static TrackRepository CreateTrackRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, fixture.Connection, NullLogger<TrackRepository>.Instance, TimeProvider.System);

    private static PlaylistHeaderRepository CreateHeaderRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, fixture.Connection, NullLogger<PlaylistHeaderRepository>.Instance, TimeProvider.System);

    [Fact(DisplayName = "track_added_after_a_reorder_is_read_back_last")]
    public async Task TrackAddedAfterReorder_ShouldBeReadBackLast()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        TrackRepository trackRepository = CreateTrackRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1, Position = 0 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 2, Position = 1 });
        MovePlaylistTracksRequestHandler move = new(repo, fixture.Connection, NullLogger<MovePlaylistTracksRequestHandler>.Instance);
        await move.Handle(new MovePlaylistTracksRequest { PlaylistId = playlistId, Tracks = [2, 1] }, CancellationToken.None);
        AddTrackToPlaylistRequestHandler add = new(repo, CreateHeaderRepository(fixture), trackRepository, fixture.Connection, NullLogger<AddTrackToPlaylistRequestHandler>.Instance);

        // Act
        Result<long> result = await add.Handle(new AddTrackToPlaylistRequest { PlaylistId = playlistId, TrackId = 3 }, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        IEnumerable<TrackEntity> tracks = await trackRepository.GetByPlaylistIdAsync(playlistId);
        Assert.Equal([2L, 1L, 3L], tracks.Select(t => t.Id));
    }

    [Fact(DisplayName = "album_added_to_a_playlist_keeps_its_track_order_after_existing_tracks")]
    public async Task AlbumAdded_ShouldKeepTrackOrderAfterExistingTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        TrackRepository trackRepository = CreateTrackRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 3, Position = 0 });
        AddAlbumToPlaylistRequestHandler add = new(repo, CreateHeaderRepository(fixture), trackRepository, fixture.Connection, NullLogger<AddAlbumToPlaylistRequestHandler>.Instance);

        // Act
        Result<long> result = await add.Handle(new AddAlbumToPlaylistRequest { PlaylistId = playlistId, AlbumId = 1 }, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        IEnumerable<TrackEntity> tracks = await trackRepository.GetByPlaylistIdAsync(playlistId);
        Assert.Equal([3L, 2L, 1L], tracks.Select(t => t.Id));
    }

    [Fact(DisplayName = "added_track_is_rolled_back_when_the_playlist_header_update_fails")]
    public async Task AddedTrack_ShouldBeRolledBack_WhenHeaderUpdateFails()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        Mock<IPlaylistHeaderRepository> headerRepository = new();
        headerRepository.Setup(r => r.GetByIdAsync(playlistId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(new PlaylistHeaderEntity { Id = playlistId, Name = "P" });
        headerRepository.Setup(r => r.UpdateAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>())).ThrowsAsync(new InvalidOperationException("DB error"));
        AddTrackToPlaylistRequestHandler add = new(repo, headerRepository.Object, CreateTrackRepository(fixture), fixture.Connection, NullLogger<AddTrackToPlaylistRequestHandler>.Instance);

        // Act
        Result<long> result = await add.Handle(new AddTrackToPlaylistRequest { PlaylistId = playlistId, TrackId = 1 }, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Empty(await repo.GetAsync(playlistId));
    }

    [Fact(DisplayName = "move_tolerates_a_track_present_twice_in_the_playlist")]
    public async Task Move_ShouldTolerateDuplicateTrack()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackRepository repo = CreateRepository(fixture);
        long playlistId = await SeedPlaylistAsync(fixture);
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1, Position = 0 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 2, Position = 1 });
        await repo.AddAsync(new PlaylistTrackEntity { PlaylistId = playlistId, TrackId = 1, Position = 2 });
        MovePlaylistTracksRequestHandler move = new(repo, fixture.Connection, NullLogger<MovePlaylistTracksRequestHandler>.Instance);

        // Act
        Result<bool> result = await move.Handle(new MovePlaylistTracksRequest { PlaylistId = playlistId, Tracks = [2, 1] }, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }
}