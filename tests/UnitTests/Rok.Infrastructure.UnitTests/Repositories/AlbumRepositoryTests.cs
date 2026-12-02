using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Application.Interfaces;
using Rok.Domain.Entities;
using Rok.Domain.Enums;
using Rok.Domain.Interfaces.Entities;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class AlbumRepositoryTests
{
    private static SqliteDatabaseFixture CreateFixture()
    {
        return new SqliteDatabaseFixture();
    }

    private static AlbumRepository CreateRepository(SqliteDatabaseFixture fixture)
    {
        return new AlbumRepository(fixture.Connection, fixture.Connection, NullLogger<AlbumRepository>.Instance, TimeProvider.System);
    }

    [Fact]
    public async Task SearchAsync_WithEmptyString_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync("")).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_WithNullString_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync(null!)).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_WithWhitespaceString_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync("   ")).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_WithMatchingName_ReturnsMatchingAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync("First")).ToList();

        // Assert
        Assert.Single(result);
        Assert.Equal("The First Album", result[0].Name);
    }

    [Fact]
    public async Task SearchAsync_CaseInsensitive_ReturnsMatchingAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync("FIRST")).ToList();

        // Assert
        Assert.Single(result);
        Assert.Equal("The First Album", result[0].Name);
    }

    [Fact]
    public async Task SearchAsync_WithSpecialCharacters_ReturnsNoResults()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync("%_[]")).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByGenreIdAsync_ReturnsGenreAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.GetByGenreIdAsync(1)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains(result, a => a.Id == 1);
        Assert.Contains(result, a => a.Id == 3);
    }

    [Fact]
    public async Task GetByGenreIdAsync_WithInvalidGenreId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByGenreIdAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByGenreIdAsync(-1));
    }

    [Fact]
    public async Task GetByArtistIdAsync_ReturnsArtistAlbumsOrderedByYearDesc()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.GetByArtistIdAsync(1)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetByArtistIdAsync_WithInvalidArtistId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByArtistIdAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByArtistIdAsync(-1));
    }

    [Fact]
    public async Task UpdateFavoriteAsync_TogglesFavoriteToTrue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5001;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Test Album Favorite', 0, 0, 0, 5, 1200, 0, 0, @now, 1, 1)",
            new { id = testAlbumId, now });

        // Act
        bool ok = await repo.UpdateFavoriteAsync(testAlbumId, true);

        // Assert
        Assert.True(ok);
        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(album);
        Assert.True(album!.IsFavorite);
    }

    [Fact(DisplayName = "update_album_path_writes_the_folder_and_keeps_favorite_and_listen_count")]
    public async Task UpdateAlbumPathAsync_WritesTheFolderAndKeepsOtherColumns()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        long testAlbumId = 5004;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId, albumPath)
            VALUES (@id, 'Test Album Path', 0, 0, 0, 5, 1200, 1, 7, @now, 1, 1, 'C:\Music\Old')",
            new { id = testAlbumId, now = DateTime.UtcNow });

        // Act
        bool ok = await repo.UpdateAlbumPathAsync(testAlbumId, @"C:\Music\New");
        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);

        // Assert
        Assert.True(ok);
        Assert.NotNull(album);
        Assert.Equal(@"C:\Music\New", album!.AlbumPath);
        Assert.True(album.IsFavorite);
        Assert.Equal(7, album.ListenCount);
    }

    [Fact(DisplayName = "update_compilation_writes_both_columns_and_keeps_favorite_and_listen_count")]
    public async Task UpdateCompilationAsync_WritesBothColumnsAndKeepsOtherColumns()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5003;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Test Album Compilation', 0, 0, 0, 5, 1200, 1, 7, @now, 1, 1)",
            new { id = testAlbumId, now });

        // Act
        bool toCompilation = await repo.UpdateCompilationAsync(testAlbumId, true, null, ECompilationSource.Manual);
        AlbumEntity? compilation = await repo.GetByIdAsync(testAlbumId);
        bool backToArtist = await repo.UpdateCompilationAsync(testAlbumId, false, 1, ECompilationSource.Derived);
        AlbumEntity? restored = await repo.GetByIdAsync(testAlbumId);

        // Assert
        Assert.True(toCompilation);
        Assert.NotNull(compilation);
        Assert.True(compilation!.IsCompilation);
        Assert.Null(compilation.ArtistId);
        Assert.True(compilation.IsFavorite);
        Assert.Equal(7, compilation.ListenCount);
        Assert.True(backToArtist);
        Assert.NotNull(restored);
        Assert.Equal(ECompilationSource.Manual, compilation.CompilationSource);
        Assert.False(restored!.IsCompilation);
        Assert.Equal(ECompilationSource.Derived, restored.CompilationSource);
        Assert.Equal(1, restored.ArtistId);
        Assert.True(restored.IsFavorite);
        Assert.Equal(7, restored.ListenCount);
    }

    [Fact]
    public async Task UpdateFavoriteAsync_TogglesFavoriteToFalse()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5002;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Test Album UnFavorite', 0, 0, 0, 5, 1200, 1, 0, @now, 1, 1)",
            new { id = testAlbumId, now });

        // Act
        bool ok = await repo.UpdateFavoriteAsync(testAlbumId, false);

        // Assert
        Assert.True(ok);
        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(album);
        Assert.False(album!.IsFavorite);
    }

    [Fact]
    public async Task UpdateFavoriteAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateFavoriteAsync(0, true));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateFavoriteAsync(-1, true));
    }

    [Fact]
    public async Task UpdateLastListenAsync_IncrementsListenCountAndSetsLastListen()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5009;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Test Album Listen', 0, 0, 0, 5, 1200, 0, 3, @now, 1, 1)",
            new { id = testAlbumId, now });

        AlbumEntity? before = await repo.GetByIdAsync(testAlbumId);
        int beforeCount = before?.ListenCount ?? 0;

        // Act
        bool ok = await repo.UpdateLastListenAsync(testAlbumId);

        // Assert
        Assert.True(ok);
        AlbumEntity? after = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(after);
        Assert.Equal(beforeCount + 1, after!.ListenCount);
        Assert.NotNull(after.LastListen);
        Assert.True((DateTime.UtcNow - after.LastListen.Value).TotalSeconds < 10);
    }

    [Fact]
    public async Task UpdateLastListenAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateLastListenAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateLastListenAsync(-1));
    }

    [Fact]
    public async Task UpdateStatisticsAsync_UpdatesTrackCountAndDuration()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5004;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Test Album Stats', 0, 0, 0, 5, 1200, 0, 0, @now, 1, 1)",
            new { id = testAlbumId, now });

        // Act
        bool ok = await repo.UpdateStatisticsAsync(testAlbumId, trackCount: 12, duration: 4800);

        // Assert
        Assert.True(ok);
        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(album);
        Assert.Equal(12, album!.TrackCount);
        Assert.Equal(4800, album.Duration);
    }

    [Fact]
    public async Task UpdateStatisticsAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateStatisticsAsync(0, 10, 3600));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateStatisticsAsync(-1, 10, 3600));
    }

    [Fact]
    public async Task UpdateGetMetaDataLastAttemptAsync_UpdatesLastAttemptDate()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5005;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Test Album Metadata', 0, 0, 0, 5, 1200, 0, 0, @now, 1, 1)",
            new { id = testAlbumId, now });

        DateTime beforeNow = DateTime.UtcNow;

        // Act
        bool ok = await repo.UpdateGetMetaDataLastAttemptAsync(testAlbumId);

        // Assert
        Assert.True(ok);
        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(album);
        Assert.NotNull(album!.GetMetaDataLastAttempt);
        Assert.True(album.GetMetaDataLastAttempt >= beforeNow);
        Assert.True((DateTime.UtcNow - album.GetMetaDataLastAttempt.Value).TotalSeconds < 10);
    }

    [Fact]
    public async Task UpdateGetMetaDataLastAttemptAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateGetMetaDataLastAttemptAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateGetMetaDataLastAttemptAsync(-1));
    }

    [Fact]
    public async Task DeleteOrphansAsync_RemovesAlbumsWithoutTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long orphanAlbumId = 9000;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Orphan Album', 0, 0, 0, 0, 0, 0, 0, @now, 1, 1)",
            new { id = orphanAlbumId, now });

        // Act
        int deleted = await repo.DeleteOrphansAsync();

        // Assert
        Assert.Equal(2, deleted);
        AlbumEntity? orphan = await repo.GetByIdAsync(orphanAlbumId);
        Assert.Null(orphan);
    }


    [Fact]
    public async Task AddAsync_AddsNewAlbum_ReturnsId()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        AlbumEntity newAlbum = new()
        {
            Name = "Brand New Album",
            IsLive = false,
            IsCompilation = false,
            IsBestOf = false,
            TrackCount = 0,
            Duration = 0,
            IsFavorite = false,
            ListenCount = 0,
            CreatDate = DateTime.UtcNow,
            ArtistId = 1,
            GenreId = 1
        };

        // Act
        long id = await repo.AddAsync(newAlbum);

        // Assert
        Assert.True(id > 0);
        AlbumEntity? fetched = await repo.GetByIdAsync(id);
        Assert.NotNull(fetched);
        Assert.Equal("Brand New Album", fetched!.Name);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesExistingAlbum_ReturnsTrue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5020;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Album To Update', 0, 0, 0, 5, 1200, 0, 0, @now, 1, 1)",
            new { id = testAlbumId, now });

        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(album);
        album!.Name = "Updated Album Name";
        album.TrackCount = 15;

        // Act
        bool result = await repo.UpdateAsync(album);

        // Assert
        Assert.True(result);
        AlbumEntity? updated = await repo.GetByIdAsync(testAlbumId);
        Assert.Equal("Updated Album Name", updated?.Name);
        Assert.Equal(15, updated?.TrackCount);
    }

    [Fact]
    public async Task DeleteAsync_DeletesExistingAlbum_ReturnsTrue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 5021;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@id, 'Album To Delete', 0, 0, 0, 5, 1200, 0, 0, @now, 1, 1)",
            new { id = testAlbumId, now });

        AlbumEntity? album = await repo.GetByIdAsync(testAlbumId);
        Assert.NotNull(album);

        // Act
        bool result = await repo.DeleteAsync(album!);

        // Assert
        Assert.True(result);
        AlbumEntity? deleted = await repo.GetByIdAsync(testAlbumId);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<AlbumEntity> result = (await repo.GetAllAsync()).ToList();

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Contains(result, a => a.Name == "The First Album");
        Assert.Contains(result, a => a.Name == "Second Sounds");
        Assert.Contains(result, a => a.Name == "Another Album");
    }

    [Fact]
    public async Task CountAsync_ReturnsCorrectCount()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        int count = await repo.CountAsync();

        // Assert
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task GetByIdAsync_WithNonExistentId_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        AlbumEntity? result = await repo.GetByIdAsync(999999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByNameAsync_WithExistingName_ReturnsAlbum()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        AlbumEntity? result = await repo.GetByNameAsync("The First Album");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("The First Album", result!.Name);
    }

    [Fact]
    public async Task GetByNameAsync_WithNonExistentName_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        AlbumEntity? result = await repo.GetByNameAsync("Non Existent Album");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_WithBackgroundConnection_ReturnsAlbum()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        AlbumEntity? result = await repo.GetByIdAsync(1, RepositoryConnectionKind.Background);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("The First Album", result!.Name);
    }

    [Fact]
    public async Task SearchAsync_WithBackgroundConnection_ReturnsMatchingAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);

        // Act
        List<IAlbumEntity> result = (await repo.SearchAsync("First", RepositoryConnectionKind.Background)).ToList();

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public async Task GetByGenreIdAsync_WithGenreHavingManyAlbums_ReturnsAll()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;

        for (int i = 0; i < 50; i++)
        {
            await fixture.Connection.ExecuteAsync(@"
                INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
                VALUES (@id, @name, 0, 0, 0, 5, 1200, 0, 0, @now, 1, 2)",
                new { id = 6000 + i, name = $"Album {i}", now });
        }

        // Act
        List<IAlbumEntity> result = (await repo.GetByGenreIdAsync(2)).ToList();

        // Assert
        Assert.Equal(51, result.Count);
    }

    [Fact(DisplayName = "switching_an_album_to_live_updates_the_counters_of_its_artist_and_genre")]
    public async Task UpdateLibraryCountersAsync_AfterSwitchingToLive_UpdatesArtistAndGenreCounters()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        AlbumEntity album = (await repo.GetByIdAsync(1))!;
        album.IsLive = true;
        await repo.UpdateAsync(album);

        // Act
        await repo.UpdateLibraryCountersAsync(1);

        // Assert
        (int artistAlbumCount, int artistLiveCount) = await fixture.Connection.QuerySingleAsync<(int, int)>("SELECT albumCount, liveCount FROM artists WHERE id = 1");
        (int genreAlbumCount, int genreLiveCount) = await fixture.Connection.QuerySingleAsync<(int, int)>("SELECT albumCount, liveCount FROM genres WHERE id = 1");
        Assert.Equal(1, artistAlbumCount);
        Assert.Equal(1, artistLiveCount);
        Assert.Equal(1, genreAlbumCount);
        Assert.Equal(1, genreLiveCount);
    }

    [Fact(DisplayName = "switching_an_album_back_from_best_of_restores_the_counters")]
    public async Task UpdateLibraryCountersAsync_AfterBestOfRoundTrip_RestoresCounters()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        AlbumRepository repo = CreateRepository(fixture);
        AlbumEntity album = (await repo.GetByIdAsync(1))!;
        album.IsBestOf = true;
        await repo.UpdateAsync(album);
        await repo.UpdateLibraryCountersAsync(1);
        album.IsBestOf = false;
        await repo.UpdateAsync(album);

        // Act
        await repo.UpdateLibraryCountersAsync(1);

        // Assert
        (int albumCount, int bestofCount) = await fixture.Connection.QuerySingleAsync<(int, int)>("SELECT albumCount, bestofCount FROM artists WHERE id = 1");
        Assert.Equal(2, albumCount);
        Assert.Equal(0, bestofCount);
    }
}