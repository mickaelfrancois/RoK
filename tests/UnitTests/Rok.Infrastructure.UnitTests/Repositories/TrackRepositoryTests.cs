using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Tag;
using Rok.Domain.Entities;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class TrackRepositoryTests
{
    private static SqliteDatabaseFixture CreateFixture()
    {
        return new SqliteDatabaseFixture();
    }

    private static TrackRepository CreateRepository(SqliteDatabaseFixture fixture)
    {
        return new TrackRepository(fixture.Connection, fixture.Connection, NullLogger<TrackRepository>.Instance, TimeProvider.System);
    }

    [Fact]
    public async Task GetPendingTagWritesAsync_ReturnsRowsOfExistingTracksOnly()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        fixture.Connection.Execute("INSERT INTO pendingTagWrites(trackId, fields) VALUES (1, 3), (3, 16)");
        fixture.Connection.Execute("PRAGMA foreign_keys = OFF");
        fixture.Connection.Execute("INSERT INTO pendingTagWrites(trackId, fields) VALUES (9999, 8)");
        fixture.Connection.Execute("PRAGMA foreign_keys = ON");

        // Act
        List<PendingTagWrite> result = (await repo.GetPendingTagWritesAsync()).OrderBy(p => p.TrackId).ToList();

        // Assert
        Assert.Equal(
            [new PendingTagWrite(1, ETagWriteFields.Album | ETagWriteFields.Artist), new PendingTagWrite(3, ETagWriteFields.Disc)],
            result);
    }

    [Fact]
    public async Task GetPendingTagWritesAsync_WithoutRows_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        IEnumerable<PendingTagWrite> result = await repo.GetPendingTagWritesAsync(RepositoryConnectionKind.Background);

        // Assert
        Assert.Empty(result);
    }

    [Fact(DisplayName = "track_import_loads_pending_fields_through_the_real_repository")]
    public async Task TrackImport_LoadCache_ReadsPendingFieldsThroughTheRealRepository()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        fixture.Connection.Execute("INSERT INTO pendingTagWrites(trackId, fields) VALUES (1, 5), (3, 16)");
        Rok.Import.TrackImport import = new(repo);

        // Act
        await import.LoadCacheAsync();

        // Assert
        Assert.Equal(ETagWriteFields.Album | ETagWriteFields.Year, import.GetPendingFields(1));
        Assert.Equal(ETagWriteFields.Disc, import.GetPendingFields(3));
        Assert.Equal(ETagWriteFields.None, import.GetPendingFields(2));
    }

    [Fact]
    public async Task SearchAsync_WithEmptyString_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("")).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_WithNullString_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync(null!)).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_WithWhitespaceString_ReturnsEmptyCollection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("   ")).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_WithMatchingTitle_ReturnsMatchingTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("t1")).ToList();

        // Assert
        Assert.Single(result);
        Assert.Equal("t1", result[0].Title);
    }

    [Fact]
    public async Task SearchAsync_CaseInsensitive_ReturnsMatchingTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("T1")).ToList();

        // Assert
        Assert.Single(result);
        Assert.Equal("t1", result[0].Title);
    }

    [Fact]
    public async Task SearchAsync_WithPartialMatch_ReturnsMatchingTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("t")).ToList();

        // Assert
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public async Task SearchAsync_WithSpecialCharacters_ReturnsNoResults()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("%_[]")).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByPlaylistIdAsync_ReturnsPlaylistTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testPlaylistId = 8001;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Playlists(id, name, type, creatDate) 
            VALUES (@id, 'Test Playlist', 1, @now)",
            new { id = testPlaylistId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO PlaylistTracks(id, playlistId, trackId, position, listened, creatDate)
            VALUES (8001, @playlistId, 1, 0, 0, @now)",
            new { playlistId = testPlaylistId, now });

        // Act
        List<TrackEntity> result = (await repo.GetByPlaylistIdAsync(testPlaylistId)).ToList();

        // Assert
        Assert.Single(result);
        Assert.Contains(result, t => t.Id == 1);
    }

    [Fact]
    public async Task GetByPlaylistIdAsync_WithInvalidPlaylistId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByPlaylistIdAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByPlaylistIdAsync(-1));
    }

    [Fact]
    public async Task GetByGenreIdAsync_ReturnsGenreTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, genreId)
            VALUES (8002, 'Track With Genre', 180, 1000, 128, '/test8002', @now, 0, 0, 0, 0, @now, 1, 1, 1, 1)",
            new { now });

        // Act
        List<TrackEntity> result = (await repo.GetByGenreIdAsync(1)).ToList();

        // Assert
        Assert.Single(result);
        Assert.Contains(result, t => t.Id == 8002);
    }

    [Fact]
    public async Task GetByArtistIdAsync_ReturnsArtistTracksOrdered()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testArtistId = 8100;
        long testAlbumId = 8101;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate)
            VALUES (@artistId, 'Test Artist Order', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)",
            new { artistId = testArtistId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId, year)
            VALUES (@albumId, 'Test Album Order', 0, 0, 0, 2, 600, 0, 0, @now, @artistId, 1, 2020)",
            new { albumId = testAlbumId, artistId = testArtistId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES 
            (8102, 'Track Order 1', 180, 1000, 128, '/test8102', @now, 0, 0, 0, 0, @now, @albumId, @artistId, 2),
            (8103, 'Track Order 2', 200, 1200, 128, '/test8103', @now, 0, 0, 0, 0, @now, @albumId, @artistId, 1)",
            new { albumId = testAlbumId, artistId = testArtistId, now });

        // Act
        List<TrackEntity> result = (await repo.GetByArtistIdAsync(testArtistId)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal(1, result[0].TrackNumber);
        Assert.Equal(2, result[1].TrackNumber);
    }

    [Fact]
    public async Task GetByArtistIdAsync_WithMultipleIds_ReturnsRandomLimitedSelection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        long[] artistIds = new long[] { 1, 2 };

        // Act
        List<TrackEntity> result = (await repo.GetByArtistIdAsync(artistIds, limit: 2)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetByArtistIdAsync_WithEmptyIds_ReturnsEmpty()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        long[] artistIds = Array.Empty<long>();

        // Act
        List<TrackEntity> result = (await repo.GetByArtistIdAsync(artistIds, limit: 10)).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByArtistIdAsync_WithNullIds_ReturnsEmpty()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.GetByArtistIdAsync(null!, limit: 10)).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByAlbumIdAsync_ReturnsAlbumTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 8110;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@albumId, 'Test Album Tracks', 0, 0, 0, 2, 600, 0, 0, @now, 1, 1)",
            new { albumId = testAlbumId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES 
            (8111, 'Album Track 1', 180, 1000, 128, '/test8111', @now, 0, 0, 0, 0, @now, @albumId, 1, 1),
            (8112, 'Album Track 2', 200, 1200, 128, '/test8112', @now, 0, 0, 0, 0, @now, @albumId, 1, 2)",
            new { albumId = testAlbumId, now });

        // Act
        List<TrackEntity> result = (await repo.GetByAlbumIdAsync(testAlbumId)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains(result, t => t.Id == 8111);
        Assert.Contains(result, t => t.Id == 8112);
    }

    [Fact]
    public async Task GetByAlbumIdAsync_WithSingleAlbum_ReturnsTracksOrderedByTrackNumber()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testAlbumId = 8210;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@albumId, 'Ordered Album', 0, 0, 0, 3, 600, 0, 0, @now, 1, 1)",
            new { albumId = testAlbumId, now });

        // Insert tracks with ascending ids but track numbers out of order (3, 1, 2).
        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES
            (8211, 'Third', 180, 1000, 128, '/test8211', @now, 0, 0, 0, 0, @now, @albumId, 1, 3),
            (8212, 'First', 200, 1200, 128, '/test8212', @now, 0, 0, 0, 0, @now, @albumId, 1, 1),
            (8213, 'Second', 200, 1200, 128, '/test8213', @now, 0, 0, 0, 0, @now, @albumId, 1, 2)",
            new { albumId = testAlbumId, now });

        // Act
        List<TrackEntity> result = (await repo.GetByAlbumIdAsync(testAlbumId)).ToList();

        // Assert
        Assert.Equal(new int?[] { 1, 2, 3 }, result.Select(t => t.TrackNumber));
    }

    [Fact]
    public async Task GetByAlbumIdAsync_WithInvalidAlbumId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByAlbumIdAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.GetByAlbumIdAsync(-1));
    }

    [Fact]
    public async Task GetByAlbumIdAsync_WithMultipleIds_ReturnsRandomLimitedSelection()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        long[] albumIds = new long[] { 1, 2 };

        // Act
        List<TrackEntity> result = (await repo.GetByAlbumIdAsync(albumIds, limit: 2)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetByAlbumIdAsync_WithEmptyIds_ReturnsEmpty()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        long[] albumIds = Array.Empty<long>();

        // Act
        List<TrackEntity> result = (await repo.GetByAlbumIdAsync(albumIds, limit: 10)).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByAlbumIdAsync_WithNullIds_ReturnsEmpty()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.GetByAlbumIdAsync(null!, limit: 10)).ToList();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task UpdateScoreAsync_UpdatesScore()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8003;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Test Track Score', 180, 1000, 128, '/test8003', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        // Act
        bool ok = await repo.UpdateScoreAsync(testTrackId, 8);

        // Assert
        Assert.True(ok);
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        Assert.Equal(8, track!.Score);
    }

    [Fact]
    public async Task UpdateScoreAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateScoreAsync(0, 5));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateScoreAsync(-1, 5));
    }

    [Fact]
    public async Task UpdateLastListenAsync_IncrementsListenCountAndSetsLastListen()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8004;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Test Track Listen', 180, 1000, 128, '/test8004', @now, 0, 0, 3, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        TrackEntity? before = await repo.GetByIdAsync(testTrackId);
        int beforeCount = before?.ListenCount ?? 0;

        // Act
        bool ok = await repo.UpdateLastListenAsync(testTrackId);

        // Assert
        Assert.True(ok);
        TrackEntity? after = await repo.GetByIdAsync(testTrackId);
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
        TrackRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateLastListenAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateLastListenAsync(-1));
    }

    [Fact]
    public async Task UpdateSkipCountAsync_IncrementsSkipCountAndSetsLastSkip()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8005;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Test Track Skip', 180, 1000, 128, '/test8005', @now, 0, 0, 0, 2, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        TrackEntity? before = await repo.GetByIdAsync(testTrackId);
        int beforeCount = before?.SkipCount ?? 0;

        // Act
        bool ok = await repo.UpdateSkipCountAsync(testTrackId);

        // Assert
        Assert.True(ok);
        TrackEntity? after = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(after);
        Assert.Equal(beforeCount + 1, after!.SkipCount);
        Assert.NotNull(after.LastSkip);
        Assert.True((DateTime.UtcNow - after.LastSkip.Value).TotalSeconds < 10);
    }

    [Fact]
    public async Task UpdateSkipCountAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateSkipCountAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateSkipCountAsync(-1));
    }

    [Fact]
    public async Task UpdateFileDateAsync_UpdatesFileDate()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8006;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Test Track FileDate', 180, 1000, 128, '/test8006', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        DateTime newFileDate = new(2023, 6, 15, 10, 30, 0, DateTimeKind.Utc);

        // Act
        bool ok = await repo.UpdateFileDateAsync(testTrackId, newFileDate);

        // Assert
        Assert.True(ok);
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        Assert.Equal(newFileDate, track!.FileDate);
    }

    [Fact]
    public async Task UpdateFileDateAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime fileDate = DateTime.UtcNow;

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateFileDateAsync(0, fileDate));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateFileDateAsync(-1, fileDate));
    }

    [Fact(DisplayName = "update_tag_fields_and_file_info_writes_edit_date_in_local_time_like_the_import")]
    public async Task UpdateTagFieldsAndFileInfoAsync_WritesEditDateInLocalTime()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2025, 6, 1, 10, 0, 0, TimeSpan.Zero));
        timeProvider.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test"));
        TrackRepository repo = new(fixture.Connection, fixture.Connection, NullLogger<TrackRepository>.Instance, timeProvider);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8103;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Old Title', 180, 1000, 128, '/test8103', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        // Act
        await repo.UpdateTagFieldsAndFileInfoAsync(testTrackId, new TagFieldValues("New Title", 1, null, "", null), now, 4242);

        // Assert
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.Equal(new DateTime(2025, 6, 1, 12, 0, 0), track!.EditDate);
    }

    [Fact(DisplayName = "update_tag_fields_and_file_info_round_trips_through_get_by_id")]
    public async Task UpdateTagFieldsAndFileInfoAsync_RoundTripsThroughGetById()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8111;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Old Title', 180, 1000, 128, '/test8111', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        DateTime newFileDate = new(2024, 3, 9, 14, 25, 36, 123, DateTimeKind.Utc);
        TagFieldValues values = new("New Title", 7, 2, "Bach; Handel", 128);

        // Act
        bool ok = await repo.UpdateTagFieldsAndFileInfoAsync(testTrackId, values, newFileDate, 4242);

        // Assert
        Assert.True(ok);
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        Assert.Equal("New Title", track!.Title);
        Assert.Equal(7, track.TrackNumber);
        Assert.Equal(2, track.Disc);
        Assert.Equal("Bach; Handel", track.Composers);
        Assert.Equal(128, track.Bpm);
        Assert.Equal(newFileDate.Ticks, track.FileDate.Ticks);
        Assert.Equal(4242, track.Size);
        Assert.NotNull(track.EditDate);
    }

    [Fact(DisplayName = "update_tag_fields_and_file_info_stores_empty_composers_and_absent_numbers_as_null")]
    public async Task UpdateTagFieldsAndFileInfoAsync_StoresNulls()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8112;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, disc, composers, bpm)
            VALUES (@id, 'Old Title', 180, 1000, 128, '/test8112', @now, 0, 0, 0, 0, @now, 1, 1, 1, 3, 'Old', 90)",
            new { id = testTrackId, now });

        // Act
        await repo.UpdateTagFieldsAndFileInfoAsync(testTrackId, new TagFieldValues("T", 1, null, "", null), now, 10);

        // Assert
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        Assert.Null(track!.Disc);
        Assert.Null(track.Composers);
        Assert.Null(track.Bpm);
    }

    [Fact(DisplayName = "update_tag_fields_and_file_info_keeps_score_listen_count_album_artist_and_playlist_links")]
    public async Task UpdateTagFieldsAndFileInfoAsync_KeepsUntouchedFields()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8113;
        long testPlaylistId = 8113;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Old Title', 180, 1000, 128, '/test8113', @now, 0, 7, 5, 2, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Playlists(id, name, type, creatDate)
            VALUES (@id, 'Keep Playlist', 1, @now)",
            new { id = testPlaylistId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO PlaylistTracks(id, playlistId, trackId, position, listened, creatDate)
            VALUES (8113, @playlistId, @trackId, 0, 0, @now)",
            new { playlistId = testPlaylistId, trackId = testTrackId, now });

        // Act
        bool ok = await repo.UpdateTagFieldsAndFileInfoAsync(testTrackId, new TagFieldValues("New Title", 4, 1, "C", 100), now.AddDays(-1), 2000);

        // Assert
        Assert.True(ok);
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        Assert.Equal(7, track!.Score);
        Assert.Equal(5, track.ListenCount);
        Assert.Equal(2, track.SkipCount);
        Assert.Equal(1, track.AlbumId);
        Assert.Equal(1, track.ArtistId);
        int links = await fixture.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM playlisttracks WHERE playlistId = @playlistId AND trackId = @trackId",
            new { playlistId = testPlaylistId, trackId = testTrackId });
        Assert.Equal(1, links);
    }

    [Fact(DisplayName = "update_tag_fields_and_file_info_with_invalid_id_throws")]
    public async Task UpdateTagFieldsAndFileInfoAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        TagFieldValues values = new("Title", 1, null, "", null);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateTagFieldsAndFileInfoAsync(0, values, DateTime.UtcNow, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateTagFieldsAndFileInfoAsync(-1, values, DateTime.UtcNow, 1));
    }

    [Fact]
    public async Task UpdateGetLyricsLastAttemptAsync_UpdatesLastAttemptDate()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8007;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Test Track Lyrics', 180, 1000, 128, '/test8007', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        DateTime beforeNow = DateTime.UtcNow;

        // Act
        bool ok = await repo.UpdateGetLyricsLastAttemptAsync(testTrackId);

        // Assert
        Assert.True(ok);
        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        Assert.NotNull(track!.GetLyricsLastAttempt);
        Assert.True(track.GetLyricsLastAttempt >= beforeNow);
        Assert.True((DateTime.UtcNow - track.GetLyricsLastAttempt.Value).TotalSeconds < 10);
    }

    [Fact]
    public async Task UpdateGetLyricsLastAttemptAsync_WithInvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateGetLyricsLastAttemptAsync(0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.UpdateGetLyricsLastAttemptAsync(-1));
    }

    [Fact]
    public async Task AddAsync_AddsNewTrack_ReturnsId()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        TrackEntity newTrack = new()
        {
            Title = "Brand New Track",
            Duration = 240,
            Size = 5000,
            Bitrate = 320,
            MusicFile = "/music/new-track-8010.mp3",
            FileDate = DateTime.UtcNow,
            IsLive = false,
            Score = 0,
            ListenCount = 0,
            SkipCount = 0,
            CreatDate = DateTime.UtcNow,
            AlbumId = 1,
            ArtistId = 1,
            TrackNumber = 10
        };

        // Act
        long id = await repo.AddAsync(newTrack);

        // Assert
        Assert.True(id > 0);
        TrackEntity? fetched = await repo.GetByIdAsync(id);
        Assert.NotNull(fetched);
        Assert.Equal("Brand New Track", fetched!.Title);
    }

    [Fact(DisplayName = "track_repository_round_trips_the_compilation_flag")]
    public async Task AddAndUpdateAsync_HasCompilationFlag_IsReadBackUnchanged()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        TrackEntity newTrack = new()
        {
            Title = "Flagged Track",
            Duration = 240,
            Size = 5000,
            Bitrate = 320,
            MusicFile = "/music/flagged-track-8011.mp3",
            FileDate = DateTime.UtcNow,
            CreatDate = DateTime.UtcNow,
            AlbumId = 1,
            ArtistId = 1,
            TrackNumber = 11,
            HasCompilationFlag = true
        };

        // Act
        long id = await repo.AddAsync(newTrack);
        TrackEntity? added = await repo.GetByIdAsync(id);
        TrackEntity? listed = (await repo.GetAllAsync()).SingleOrDefault(t => t.Id == id);

        added!.HasCompilationFlag = false;
        await repo.UpdateAsync(added);
        TrackEntity? updated = await repo.GetByIdAsync(id);

        // Assert
        Assert.NotNull(listed);
        Assert.True(listed!.HasCompilationFlag);
        Assert.False(updated!.HasCompilationFlag);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesExistingTrack_ReturnsTrue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8020;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Track To Update', 180, 1000, 128, '/test8020', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);
        track!.Title = "Updated Track Title";
        track.Score = 9;

        // Act
        bool result = await repo.UpdateAsync(track);

        // Assert
        Assert.True(result);
        TrackEntity? updated = await repo.GetByIdAsync(testTrackId);
        Assert.Equal("Updated Track Title", updated?.Title);
        Assert.Equal(9, updated?.Score);
    }

    [Fact]
    public async Task DeleteAsync_DeletesExistingTrack_ReturnsTrue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        long testTrackId = 8021;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (@id, 'Track To Delete', 180, 1000, 128, '/test8021', @now, 0, 0, 0, 0, @now, 1, 1, 1)",
            new { id = testTrackId, now });

        TrackEntity? track = await repo.GetByIdAsync(testTrackId);
        Assert.NotNull(track);

        // Act
        bool result = await repo.DeleteAsync(track!);

        // Assert
        Assert.True(result);
        TrackEntity? deleted = await repo.GetByIdAsync(testTrackId);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.GetAllAsync()).ToList();

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Contains(result, t => t.Title == "t1");
        Assert.Contains(result, t => t.Title == "t2");
        Assert.Contains(result, t => t.Title == "t3");
    }

    [Fact]
    public async Task CountAsync_ReturnsCorrectCount()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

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
        TrackRepository repo = CreateRepository(fixture);

        // Act
        TrackEntity? result = await repo.GetByIdAsync(999999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByNameAsync_WithExistingTitle_ReturnsTrack()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        TrackEntity? result = await repo.GetByNameAsync("t1");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("t1", result!.Title);
    }

    [Fact]
    public async Task GetByNameAsync_WithNonExistentTitle_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        TrackEntity? result = await repo.GetByNameAsync("Non Existent Track");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_WithBackgroundConnection_ReturnsTrack()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        TrackEntity? result = await repo.GetByIdAsync(1, RepositoryConnectionKind.Background);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("t1", result!.Title);
    }

    [Fact]
    public async Task SearchAsync_WithBackgroundConnection_ReturnsMatchingTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = (await repo.SearchAsync("t1", RepositoryConnectionKind.Background)).ToList();

        // Assert
        Assert.Single(result);
    }

    [Fact(DisplayName = "GetByAlbumIdAsync_WithManyAlbums_ReturnsTracksFromManyDistinctArtists")]
    public async Task GetByAlbumIdAsync_WithManyAlbums_ReturnsTracksFromManyDistinctArtists()
    {
        // Arrange
        // Seed 50 albums each belonging to a distinct artist, with 3 tracks each.
        // Ids start at 9000+ to avoid collision with the global seed and other tests.
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        const int albumCount = 50;
        const int tracksPerAlbum = 3;

        var albumIds = new List<long>(albumCount);

        for (int i = 0; i < albumCount; i++)
        {
            long artistId = 9000 + i;
            long albumId = 9000 + i;

            await fixture.Connection.ExecuteAsync(@"
                INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate)
                VALUES (@artistId, @name, 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)",
                new { artistId, name = $"ManyArtist_{i}", now });

            await fixture.Connection.ExecuteAsync(@"
                INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
                VALUES (@albumId, @name, 0, 0, 0, @trackCount, 600, 0, 0, @now, @artistId, 1)",
                new { albumId, name = $"ManyAlbum_{i}", trackCount = tracksPerAlbum, artistId, now });

            for (int t = 0; t < tracksPerAlbum; t++)
            {
                long trackId = 9000 + (i * tracksPerAlbum) + t;

                await fixture.Connection.ExecuteAsync(@"
                    INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
                    VALUES (@trackId, @title, 180, 1000, 128, @musicFile, @now, 0, 0, 0, 0, @now, @albumId, @artistId, @trackNumber)",
                    new { trackId, title = $"Track_{i}_{t}", musicFile = $"/many/{trackId}", albumId, artistId, trackNumber = t + 1, now });
            }

            albumIds.Add(albumId);
        }

        // Act
        List<TrackEntity> result = (await repo.GetByAlbumIdAsync(albumIds, limit: 100)).ToList();

        // Assert
        // The threshold is intentionally low relative to the expected value (~40 distinct artists)
        // to absorb the variance of ORDER BY RANDOM() without flakiness.
        // With 50 distinct artists and 150 candidate tracks, the probability of getting fewer
        // than 25 distinct artists in a random draw of 100 is negligible.
        int distinctArtistCount = result.Select(t => t.ArtistId).Distinct().Count();
        Assert.True(distinctArtistCount >= 25,
            $"Expected at least 25 distinct artists, but got {distinctArtistCount}. ORDER BY RANDOM() may be missing.");
    }

    [Fact(DisplayName = "GetByAlbumIdAsync_WithManyAlbums_TwoCallsProduceDifferentOrderings")]
    public async Task GetByAlbumIdAsync_WithManyAlbums_TwoCallsProduceDifferentOrderings()
    {
        // Arrange
        // Seed 50 albums each belonging to a distinct artist, with 3 tracks each.
        // Ids start at 9500+ to avoid collision with the global seed and other tests.
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        const int albumCount = 50;
        const int tracksPerAlbum = 3;

        var albumIds = new List<long>(albumCount);

        for (int i = 0; i < albumCount; i++)
        {
            long artistId = 9500 + i;
            long albumId = 9500 + i;

            await fixture.Connection.ExecuteAsync(@"
                INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate)
                VALUES (@artistId, @name, 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)",
                new { artistId, name = $"OrderArtist_{i}", now });

            await fixture.Connection.ExecuteAsync(@"
                INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
                VALUES (@albumId, @name, 0, 0, 0, @trackCount, 600, 0, 0, @now, @artistId, 1)",
                new { albumId, name = $"OrderAlbum_{i}", trackCount = tracksPerAlbum, artistId, now });

            for (int t = 0; t < tracksPerAlbum; t++)
            {
                long trackId = 9500 + (i * tracksPerAlbum) + t;

                await fixture.Connection.ExecuteAsync(@"
                    INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
                    VALUES (@trackId, @title, 180, 1000, 128, @musicFile, @now, 0, 0, 0, 0, @now, @albumId, @artistId, @trackNumber)",
                    new { trackId, title = $"OrderTrack_{i}_{t}", musicFile = $"/order/{trackId}", albumId, artistId, trackNumber = t + 1, now });
            }

            albumIds.Add(albumId);
        }

        // Act
        // Repeat a few times before concluding "identical": with ~150 candidate tracks and 100 drawn,
        // the probability of two identical orderings is astronomically small — but we retry up to 3
        // times to guard against any theoretical collision.
        bool foundDifference = false;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            List<long> ids1 = (await repo.GetByAlbumIdAsync(albumIds, limit: 100))
                .Select(t => t.Id).ToList();
            List<long> ids2 = (await repo.GetByAlbumIdAsync(albumIds, limit: 100))
                .Select(t => t.Id).ToList();

            if (!ids1.SequenceEqual(ids2))
            {
                foundDifference = true;
                break;
            }
        }

        // Assert
        Assert.True(foundDifference,
            "Two successive calls to GetByAlbumIdAsync returned identical orderings across 3 attempts. ORDER BY RANDOM() may be missing.");
    }

    [Fact(DisplayName = "get_by_album_id_projects_track_and_album_replay_gain")]
    public async Task GetByAlbumIdAsync_ProjectsTrackAndAlbumReplayGain()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        const long albumId = 8410;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId, replayGainAlbumGain, replayGainAlbumPeak)
            VALUES (@albumId, 'ReplayGain Album', 0, 0, 0, 1, 180, 0, 0, @now, 1, 1, -6.5, 1.12)",
            new { albumId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, replayGainTrackGain, replayGainTrackPeak)
            VALUES (8411, 'ReplayGain Track', 180, 1000, 128, '/test8411', @now, 0, 0, 0, 0, @now, @albumId, 1, 1, -7.25, 0.98)",
            new { albumId, now });

        // Act
        TrackEntity track = Assert.Single(await repo.GetByAlbumIdAsync(albumId));

        // Assert
        Assert.Equal(-7.25, track.ReplayGainTrackGain);
        Assert.Equal(0.98, track.ReplayGainTrackPeak);
        Assert.Equal(-6.5, track.ReplayGainAlbumGain);
        Assert.Equal(1.12, track.ReplayGainAlbumPeak);
    }

    [Fact(DisplayName = "get_by_album_id_leaves_album_replay_gain_null_when_album_has_none")]
    public async Task GetByAlbumIdAsync_LeavesAlbumReplayGainNull_WhenAlbumHasNone()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        const long albumId = 8420;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId)
            VALUES (@albumId, 'Plain Album', 0, 0, 0, 1, 180, 0, 0, @now, 1, 1)",
            new { albumId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (8421, 'Plain Track', 180, 1000, 128, '/test8421', @now, 0, 0, 0, 0, @now, @albumId, 1, 1)",
            new { albumId, now });

        // Act
        TrackEntity track = Assert.Single(await repo.GetByAlbumIdAsync(albumId));

        // Assert
        Assert.Null(track.ReplayGainAlbumGain);
        Assert.Null(track.ReplayGainAlbumPeak);
        Assert.Null(track.ReplayGainTrackGain);
    }

    [Fact(DisplayName = "update_of_a_track_loaded_with_album_replay_gain_succeeds")]
    public async Task UpdateAsync_OfTrackLoadedWithAlbumReplayGain_Succeeds()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        const long albumId = 8430;

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId, replayGainAlbumGain, replayGainAlbumPeak)
            VALUES (@albumId, 'Updatable Album', 0, 0, 0, 1, 180, 0, 0, @now, 1, 1, -3.0, 0.9)",
            new { albumId, now });

        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (8431, 'Updatable Track', 180, 1000, 128, '/test8431', @now, 0, 0, 0, 0, @now, @albumId, 1, 1)",
            new { albumId, now });

        TrackEntity track = Assert.Single(await repo.GetByAlbumIdAsync(albumId));
        track.Title = "Renamed Track";

        // Act
        bool updated = await repo.UpdateAsync(track);

        // Assert
        Assert.True(updated);
        Assert.Equal("Renamed Track", Assert.Single(await repo.GetByAlbumIdAsync(albumId)).Title);
    }

    [Theory(DisplayName = "search_treats_like_wildcards_as_literal_characters")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Search_ShouldTreatWildcardsAsLiterals(string wildcard)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET title = @title WHERE id = 1", new { title = $"100{wildcard} live" });

        // Act
        IEnumerable<TrackEntity> result = await repo.SearchAsync(wildcard);

        // Assert
        Assert.Equal(1, Assert.Single(result).Id);
    }

    [Fact(DisplayName = "artist_tracks_of_two_albums_of_the_same_year_are_not_interleaved")]
    public async Task GetByArtistId_ShouldNotInterleaveAlbumsOfSameYear()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = CreateFixture();
        TrackRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Albums SET year = 2000 WHERE id IN (1, 2)");
        await fixture.Connection.ExecuteAsync(@"
            INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber)
            VALUES (4, 't4', 180, 1000, 128, '/f4', @now, 0, 0, 0, 0, @now, 2, 1, 1)", new { now = DateTime.UtcNow });

        // Act
        IEnumerable<TrackEntity> result = await repo.GetByArtistIdAsync(1);

        // Assert
        Assert.Equal([2L, 1L, 4L], result.Select(t => t.Id));
    }
}