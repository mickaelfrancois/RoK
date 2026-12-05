using Dapper;
using Microsoft.Data.Sqlite;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class LibraryHealthRepositoryTests : IClassFixture<SqliteDatabaseFixture>
{
    private readonly SqliteDatabaseFixture _fixture;
    private readonly LibraryHealthRepository _repository;

    public LibraryHealthRepositoryTests(SqliteDatabaseFixture fixture)
    {
        _fixture = fixture;
        _repository = new LibraryHealthRepository(() => new SqliteConnection(fixture.ConnectionString));
    }

    private void Execute(string sql, object? param = null) => _fixture.Connection.Execute(sql, param);

    [Fact(DisplayName = "repository_reads_tracks_with_album_and_artist_name")]
    public async Task GetTracksAsync_ReadsTracksWithAlbumAndArtistName()
    {
        // Arrange
        var now = DateTime.UtcNow;
        Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate) VALUES (1001, 'Health Artist', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now)", new { now });
        Execute("INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId) VALUES (1001, 'Health Album', 1, 0, 1, 1, 100, 0, 0, @now, 1001, 2)", new { now });
        Execute("INSERT INTO Tracks(id, title, duration, size, bitrate, sampleRate, bitsPerSample, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId, trackNumber, genreId) VALUES (1001, 'Health Track', 215, 8500000, 320, 44100, 16, '/music/h.mp3', @now, 1, 0, 0, 0, @now, 1001, 1001, NULL, 2)", new { now });

        // Act
        var rows = await _repository.GetTracksAsync(CancellationToken.None);

        // Assert
        var row = Assert.Single(rows, r => r.Id == 1001);
        Assert.Equal("Health Track", row.Title);
        Assert.Equal(1001, row.ArtistId);
        Assert.Equal("Health Artist", row.ArtistName);
        Assert.Equal(1001, row.AlbumId);
        Assert.Equal("Health Album", row.AlbumName);
        Assert.Equal(215, row.Duration);
        Assert.Equal("/music/h.mp3", row.MusicFile);
        Assert.Equal(320, row.Bitrate);
        Assert.Equal(8500000, row.Size);
        Assert.Equal(44100, row.SampleRate);
        Assert.Equal(16, row.BitsPerSample);
        Assert.Null(row.TrackNumber);
        Assert.Equal(2, row.GenreId);
    }

    [Fact(DisplayName = "repository_reads_albums_with_path_year_and_artist_name")]
    public async Task GetAlbumsAsync_ReadsAlbumsWithPathYearAndArtistName()
    {
        // Arrange
        var now = DateTime.UtcNow;
        Execute("INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId, genreId, albumPath, year) VALUES (1002, 'Path Album', 0, 0, 0, 1, 100, 0, 0, @now, 1, NULL, '/music/album', 1999)", new { now });

        // Act
        var rows = await _repository.GetAlbumsAsync(CancellationToken.None);

        // Assert
        var row = Assert.Single(rows, r => r.Id == 1002);
        Assert.Equal("Path Album", row.Name);
        Assert.Equal("/music/album", row.AlbumPath);
        Assert.Equal(1999, row.Year);
        Assert.Null(row.GenreId);
        Assert.Equal(1, row.ArtistId);
        Assert.Equal("Artist A", row.ArtistName);
        Assert.Equal(1, row.TrackCount);
    }

    [Fact(DisplayName = "repository_counts_playlist_entries_whose_track_is_gone")]
    public async Task GetPlaylistsWithMissingTracksAsync_CountsOrphanEntriesPerPlaylist()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var orphaned = _fixture.Connection.ExecuteScalar<long>("INSERT INTO Playlists(name, type, creatDate, trackCount, duration) VALUES ('Orphaned', 0, @now, 3, 0); SELECT last_insert_rowid();", new { now });
        var clean = _fixture.Connection.ExecuteScalar<long>("INSERT INTO Playlists(name, type, creatDate, trackCount, duration) VALUES ('Clean', 0, @now, 1, 0); SELECT last_insert_rowid();", new { now });
        var existingTrack = _fixture.Connection.ExecuteScalar<long>("SELECT MIN(id) FROM Tracks");
        Execute("INSERT INTO PlaylistTracks(playlistId, trackId, position, listened, creatDate) VALUES (@orphaned, @existingTrack, 0, 0, @now), (@orphaned, 880001, 1, 0, @now), (@orphaned, 880002, 2, 0, @now), (@clean, @existingTrack, 0, 0, @now)", new { orphaned, clean, existingTrack, now });

        // Act
        var rows = await _repository.GetPlaylistsWithMissingTracksAsync(CancellationToken.None);

        // Assert
        var row = Assert.Single(rows, r => r.PlaylistId == orphaned);
        Assert.Equal("Orphaned", row.Name);
        Assert.Equal(2, row.MissingTrackCount);
        Assert.DoesNotContain(rows, r => r.PlaylistId == clean);
    }

    [Fact(DisplayName = "repository_counts_albums_and_tracks_per_artist")]
    public async Task GetArtistsAsync_CountsAlbumsAndTracksPerArtist()
    {
        // Arrange
        var now = DateTime.UtcNow;
        Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate) VALUES (1003, 'Counted', 99, 99, 0, 0, 0, 0, 0, 0, 0, @now)", new { now });
        Execute("INSERT INTO Albums(id, name, isLive, isCompilation, isBestof, trackCount, duration, isFavorite, listenCount, creatDate, artistId) VALUES (1003, 'C1', 0, 0, 0, 0, 0, 0, 0, @now, 1003), (1004, 'C2', 0, 0, 0, 0, 0, 0, 0, @now, 1003)", new { now });
        Execute("INSERT INTO Tracks(id, title, duration, size, bitrate, musicFile, fileDate, isLive, score, listenCount, skipCount, creatDate, albumId, artistId) VALUES (1003, 'x1', 1, 1, 1, '/x1', @now, 0, 0, 0, 0, @now, 1003, 1003), (1004, 'x2', 1, 1, 1, '/x2', @now, 0, 0, 0, 0, @now, 1003, 1003), (1005, 'x3', 1, 1, 1, '/x3', @now, 0, 0, 0, 0, @now, 1004, 1003)", new { now });

        // Act
        var rows = await _repository.GetArtistsAsync(CancellationToken.None);

        // Assert
        var row = Assert.Single(rows, r => r.Id == 1003);
        Assert.Equal(2, row.AlbumCount);
        Assert.Equal(3, row.TrackCount);
    }

    [Fact(DisplayName = "repository_reads_rename_pending_from")]
    public async Task GetArtistsAsync_ReadsRenamePendingFrom()
    {
        // Arrange
        var now = DateTime.UtcNow;
        Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate, renamePendingFrom) VALUES (1005, 'Renamed', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now, 'Old Name')", new { now });

        // Act
        var rows = await _repository.GetArtistsAsync(CancellationToken.None);

        // Assert
        var row = Assert.Single(rows, r => r.Id == 1005);
        Assert.Equal("Old Name", row.RenamePendingFrom);
        Assert.Equal(0, row.AlbumCount);
        Assert.Equal(0, row.TrackCount);
    }

    [Fact(DisplayName = "repository_reads_the_biographies_of_the_asked_artists_only")]
    public async Task GetArtistBiographiesAsync_ReadsOnlyAskedArtistsWithABiography()
    {
        // Arrange
        var now = DateTime.UtcNow;
        Execute("INSERT INTO Artists(id, name, trackCount, albumCount, liveCount, compilationCount, bestofCount, totalDurationSeconds, disbanded, isFavorite, listenCount, creatDate, biography) VALUES (1006, 'Bio One', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now, 'Bio One is a band.'), (1007, 'Bio Blank', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now, '  '), (1008, 'Bio Other', 0, 0, 0, 0, 0, 0, 0, 0, 0, @now, 'Not asked.')", new { now });

        // Act
        var biographies = await _repository.GetArtistBiographiesAsync([1006, 1007], CancellationToken.None);

        // Assert
        var biography = Assert.Single(biographies);
        Assert.Equal(1006, biography.Key);
        Assert.Equal("Bio One is a band.", biography.Value);
    }

    [Fact(DisplayName = "repository_leaves_database_unchanged")]
    public async Task Reads_LeaveDatabaseUnchanged()
    {
        // Arrange
        var before = Counts();

        // Act
        await _repository.GetTracksAsync(CancellationToken.None);
        await _repository.GetAlbumsAsync(CancellationToken.None);
        await _repository.GetArtistsAsync(CancellationToken.None);
        await _repository.GetPlaylistsWithMissingTracksAsync(CancellationToken.None);

        // Assert
        Assert.Equal(before, Counts());
    }

    [Fact(DisplayName = "repository_sql_is_select_only")]
    public void Sql_IsSelectOnly()
    {
        // Arrange
        string[] statements = [LibraryHealthRepository.TracksSql, LibraryHealthRepository.AlbumsSql, LibraryHealthRepository.ArtistsSql, LibraryHealthRepository.PlaylistsWithMissingTracksSql];

        // Act & Assert
        Assert.All(statements, sql =>
        {
            Assert.StartsWith("SELECT", sql.TrimStart(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("INSERT", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", sql, StringComparison.OrdinalIgnoreCase);
        });
    }

    private (long Tracks, long Albums, long Artists) Counts() => (
        _fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Tracks"),
        _fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Albums"),
        _fixture.Connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Artists"));
}