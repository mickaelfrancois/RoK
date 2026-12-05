using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class LibraryRepairRepositoryTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);

    private static LibraryRepairRepository CreateRepository(SqliteDatabaseFixture fixture) => new(fixture.Connection, NullLogger<LibraryRepairRepository>.Instance);

    private static TrackRepository CreateTrackRepository(SqliteDatabaseFixture fixture) => new(fixture.Connection, fixture.Connection, NullLogger<TrackRepository>.Instance, TimeProvider.System);

    private static void Execute(SqliteDatabaseFixture fixture, string sql, object? param = null) => fixture.Connection.Execute(sql, param);

    private static void AddGenre(SqliteDatabaseFixture fixture, long id)
    {
        Execute(fixture, "INSERT INTO Genres(id, name, totalDurationSeconds, trackCount, artistCount, compilationCount, bestofCount, albumCount, liveCount, listenCount, isFavorite, creatDate) VALUES (@id, @name, 0, 9, 9, 0, 0, 9, 0, 0, 0, @Now)", new { id, name = "Genre " + id, Now });
    }

    private static void AddArtist(SqliteDatabaseFixture fixture, long id, long? genreId = null)
    {
        Execute(fixture, "INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate, genreId) VALUES (@id, @name, 9, 9, 0, 0, 0, 0, 0, 0, 0, @Now, @genreId)", new { id, name = "Artist " + id, Now, genreId });
    }

    private static void AddAlbum(SqliteDatabaseFixture fixture, long id, long artistId, long genreId, int trackCount)
    {
        Execute(fixture, "INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId) VALUES (@id, @name, 0, 0, 0, @trackCount, 0, 0, 0, @Now, @artistId, @genreId)", new { id, name = "Album " + id, trackCount, Now, artistId, genreId });
    }

    private static void AddTrack(SqliteDatabaseFixture fixture, long id, long albumId, long artistId, long genreId, long duration = 100)
    {
        Execute(fixture, "INSERT INTO Tracks(id, title, duration, size, bitrate, sampleRate, bitsPerSample, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, genreId) VALUES (@id, @title, @duration, 1000, 320, 44100, 16, @file, @Now, 0, 0, 0, 0, @Now, @albumId, @artistId, 1, @genreId)", new { id, title = "Track " + id, duration, file = $"D:\\Music\\{id}.mp3", Now, albumId, artistId, genreId });
    }

    private static long AddPlaylist(SqliteDatabaseFixture fixture, string name, params long[] trackIds)
    {
        long playlistId = fixture.Connection.ExecuteScalar<long>("INSERT INTO Playlists(name, type, creatDate, trackCount, duration) VALUES (@name, 0, @Now, @count, 0); SELECT last_insert_rowid();", new { name, Now, count = trackIds.Length });

        for (int position = 0; position < trackIds.Length; position++)
        {
            Execute(fixture, "INSERT INTO PlaylistTracks(playlistId, trackId, position, listened, creatDate) VALUES (@playlistId, @trackId, @position, 0, @Now)", new { playlistId, trackId = trackIds[position], position, Now });
        }

        return playlistId;
    }

    [Fact(DisplayName = "recount_sets_track_count_and_duration_from_the_tracks")]
    public async Task RecountAlbumsAsync_SetsCountAndDurationFromTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 14);
        AddTrack(fixture, 3001, 3001, 3001, 3001, duration: 100);
        AddTrack(fixture, 3002, 3001, 3001, 3001, duration: 250);

        // Act
        int updated = await CreateRepository(fixture).RecountAlbumsAsync([3001]);

        // Assert
        Assert.Equal(1, updated);
        var album = fixture.Connection.QuerySingle<(long TrackCount, long Duration)>("SELECT trackCount, duration FROM Albums WHERE id = 3001");
        Assert.Equal(2, album.TrackCount);
        Assert.Equal(350, album.Duration);
    }

    [Fact(DisplayName = "playlist_cleanup_removes_only_entries_of_deleted_tracks_and_refreshes_counters")]
    public async Task RemoveMissingPlaylistEntriesAsync_RemovesOnlyOrphansOfGivenPlaylists()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 1);
        AddTrack(fixture, 3001, 3001, 3001, 3001, duration: 180);
        long cleaned = AddPlaylist(fixture, "Cleaned", 3001, 990001, 990002);
        long untouched = AddPlaylist(fixture, "Untouched", 3001, 990003);

        // Act
        int removed = await CreateRepository(fixture).RemoveMissingPlaylistEntriesAsync([cleaned]);

        // Assert
        Assert.Equal(2, removed);
        Assert.Equal([3001L], fixture.Connection.Query<long>("SELECT trackId FROM PlaylistTracks WHERE playlistId = @cleaned", new { cleaned }));
        var counters = fixture.Connection.QuerySingle<(long TrackCount, long Duration)>("SELECT trackCount, duration FROM Playlists WHERE id = @cleaned", new { cleaned });
        Assert.Equal(1, counters.TrackCount);
        Assert.Equal(180, counters.Duration);
        Assert.Equal(2, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM PlaylistTracks WHERE playlistId = @untouched", new { untouched }));
    }

    [Fact(DisplayName = "refresh_after_removal_deletes_emptied_owners_and_recounts_the_others")]
    public async Task RefreshAfterTrackRemovalAsync_DeletesEmptyOwnersAndRecountsOthers()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddGenre(fixture, 3002);
        AddArtist(fixture, 3001, genreId: 3001);
        AddArtist(fixture, 3002, genreId: 3002);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 2);
        AddAlbum(fixture, 3002, 3001, 3001, trackCount: 1);
        AddAlbum(fixture, 3003, 3002, 3002, trackCount: 1);
        AddTrack(fixture, 3001, 3001, 3001, 3001, duration: 100);
        AddTrack(fixture, 3002, 3001, 3001, 3001, duration: 200);
        AddTrack(fixture, 3003, 3002, 3001, 3001, duration: 300);
        AddTrack(fixture, 3004, 3003, 3002, 3002, duration: 400);
        Execute(fixture, "DELETE FROM Tracks WHERE id IN (3002, 3003, 3004)");

        // Act
        await CreateRepository(fixture).RefreshAfterTrackRemovalAsync([3001, 3002, 3003], [3001, 3002], [3001, 3002]);

        // Assert
        Assert.Equal([3001L], fixture.Connection.Query<long>("SELECT id FROM Albums WHERE id IN (3001, 3002, 3003)"));
        Assert.Equal([3001L], fixture.Connection.Query<long>("SELECT id FROM Artists WHERE id IN (3001, 3002)"));
        Assert.Equal([3001L], fixture.Connection.Query<long>("SELECT id FROM Genres WHERE id IN (3001, 3002)"));
        var album = fixture.Connection.QuerySingle<(long TrackCount, long Duration)>("SELECT trackCount, duration FROM Albums WHERE id = 3001");
        Assert.Equal((1L, 100L), album);
        var artist = fixture.Connection.QuerySingle<(long TrackCount, long AlbumCount)>("SELECT trackCount, albumCount FROM Artists WHERE id = 3001");
        Assert.Equal((1L, 1L), artist);
        var genre = fixture.Connection.QuerySingle<(long TrackCount, long AlbumCount, long ArtistCount)>("SELECT trackCount, albumCount, artistCount FROM Genres WHERE id = 3001");
        Assert.Equal((1L, 1L, 1L), genre);
    }

    [Fact(DisplayName = "cancelled_refresh_changes_nothing")]
    public async Task RefreshAfterTrackRemovalAsync_Cancelled_ChangesNothing()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 1);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateRepository(fixture).RefreshAfterTrackRemovalAsync([3001], [3001], [3001], cts.Token));

        // Assert
        Assert.Equal(1, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Albums WHERE id = 3001"));
    }

    [Fact(DisplayName = "count_playlists_of_tracks_counts_distinct_playlists")]
    public async Task CountPlaylistsOfTracksAsync_CountsDistinctPlaylists()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 3);
        AddTrack(fixture, 3001, 3001, 3001, 3001);
        AddTrack(fixture, 3002, 3001, 3001, 3001);
        AddTrack(fixture, 3003, 3001, 3001, 3001);
        AddPlaylist(fixture, "Both", 3001, 3002);
        AddPlaylist(fixture, "One", 3002);
        AddPlaylist(fixture, "Other", 3003);

        // Act
        int count = await CreateRepository(fixture).CountPlaylistsOfTracksAsync([3001, 3002]);

        // Assert
        Assert.Equal(2, count);
    }

    [Fact(DisplayName = "count_playlists_of_no_track_is_zero")]
    public async Task CountPlaylistsOfTracksAsync_NoTrack_ReturnsZero()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();

        // Act
        int count = await CreateRepository(fixture).CountPlaylistsOfTracksAsync([]);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact(DisplayName = "deleting_whole_album_removes_album_tracks_orphan_artist_and_genre")]
    public async Task DeleteWholeAlbum_RemovesAlbumTracksOrphanArtistAndGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001, genreId: 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 2);
        AddTrack(fixture, 3001, 3001, 3001, 3001);
        AddTrack(fixture, 3002, 3001, 3001, 3001);
        long playlistId = AddPlaylist(fixture, "Mix", 3001, 3002);

        // Act
        await CreateTrackRepository(fixture).DeleteTracksAsync([3001, 3002]);
        await CreateRepository(fixture).RefreshAfterTrackRemovalAsync([3001], [3001], [3001]);

        // Assert
        Assert.Equal(0, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Tracks WHERE albumId = 3001"));
        Assert.Equal(0, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Albums WHERE id = 3001"));
        Assert.Equal(0, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Artists WHERE id = 3001"));
        Assert.Equal(0, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Genres WHERE id = 3001"));
        Assert.Equal(0, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM PlaylistTracks WHERE playlistId = @playlistId", new { playlistId }));
    }

    [Fact(DisplayName = "artist_with_another_album_is_kept")]
    public async Task DeleteWholeAlbum_ArtistWithAnotherAlbum_IsKeptAndRecounted()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001, genreId: 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 1);
        AddAlbum(fixture, 3002, 3001, 3001, trackCount: 1);
        AddTrack(fixture, 3001, 3001, 3001, 3001);
        AddTrack(fixture, 3002, 3002, 3001, 3001);

        // Act
        await CreateTrackRepository(fixture).DeleteTracksAsync([3001]);
        await CreateRepository(fixture).RefreshAfterTrackRemovalAsync([3001], [3001], [3001]);

        // Assert
        Assert.Equal(0, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Albums WHERE id = 3001"));
        var artist = fixture.Connection.QuerySingle<(long TrackCount, long AlbumCount)>("SELECT trackCount, albumCount FROM Artists WHERE id = 3001");
        Assert.Equal((1L, 1L), artist);
        Assert.Equal(1, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Genres WHERE id = 3001"));
    }

    [Fact(DisplayName = "partial_removal_keeps_album_and_recounts_it")]
    public async Task DeleteAlbumTracks_PartialRemoval_KeepsAlbumAndRecountsIt()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AddGenre(fixture, 3001);
        AddArtist(fixture, 3001, genreId: 3001);
        AddAlbum(fixture, 3001, 3001, 3001, trackCount: 2);
        AddTrack(fixture, 3001, 3001, 3001, 3001, duration: 100);
        AddTrack(fixture, 3002, 3001, 3001, 3001, duration: 250);

        // Act
        await CreateTrackRepository(fixture).DeleteTracksAsync([3001]);
        await CreateRepository(fixture).RefreshAfterTrackRemovalAsync([3001], [3001], [3001]);

        // Assert
        var album = fixture.Connection.QuerySingle<(long TrackCount, long Duration)>("SELECT trackCount, duration FROM Albums WHERE id = 3001");
        Assert.Equal((1L, 250L), album);
        Assert.Equal(1, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Artists WHERE id = 3001"));
        Assert.Equal(1, fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Genres WHERE id = 3001"));
    }
}