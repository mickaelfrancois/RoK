using Dapper;
using Microsoft.Extensions.Time.Testing;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class AlbumReplacementRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2031, 2, 3, 4, 5, 6, TimeSpan.Zero);

    private static AlbumReplacementRepository CreateRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, new FakeTimeProvider(Now));

    private static ReplaceAlbumPlan CreatePlan(LibraryAlbum album, string newName, params TrackReplacement[] replacements) =>
        new("/rip", album, "/lib", newName, replacements, [], [], [], []);

    private static TrackReplacement Replace(LibraryTrack track, string destination) =>
        new(new RipFile(destination + ".rip", "t", 1, 100, 320000, "Artist A", "Album"), track, destination, 1.0, false);

    [Fact(DisplayName = "get_album_reads_tracks_artist_genre_and_flags")]
    public async Task GetAlbumAsync_ReturnsTracksArtistAndGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);

        // Act
        LibraryAlbum? album = await repo.GetAlbumAsync(1);

        // Assert
        Assert.NotNull(album);
        Assert.Equal("The First Album", album.Name);
        Assert.Equal("Artist A", album.ArtistName);
        Assert.Equal("Rock", album.GenreName);
        Assert.False(album.ArtistRenamePending);
        Assert.False(album.HasPendingTagWrites);
        Assert.Equal([2L, 1L], album.Tracks.Select(t => t.Id));
        Assert.Equal(new LibraryTrack(2, "t2", 1, 200, 128, "/f2", "Artist A", null), album.Tracks[0]);
    }

    [Fact(DisplayName = "get_album_returns_null_for_an_unknown_album")]
    public async Task GetAlbumAsync_UnknownAlbum_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);

        // Act
        LibraryAlbum? album = await repo.GetAlbumAsync(999);

        // Assert
        Assert.Null(album);
    }

    [Fact(DisplayName = "get_album_flags_the_pending_artist_rename_and_pending_tag_writes")]
    public async Task GetAlbumAsync_PendingRenameAndWrites_AreFlagged()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        fixture.Connection.Execute("UPDATE Artists SET renamePendingFrom = 'Old name' WHERE id = 1");
        fixture.Connection.Execute("INSERT INTO pendingTagWrites(trackId, fields) VALUES (1, @fields)", new { fields = (int)ETagWriteFields.Album });

        // Act
        LibraryAlbum? album = await repo.GetAlbumAsync(1);
        LibraryAlbum? other = await repo.GetAlbumAsync(3);

        // Assert
        Assert.True(album!.ArtistRenamePending);
        Assert.True(album.HasPendingTagWrites);
        Assert.False(other!.HasPendingTagWrites);
    }

    [Fact(DisplayName = "get_album_headers_reads_every_album_without_tracks")]
    public async Task GetAlbumHeadersAsync_ReturnsEveryAlbumWithoutTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);

        // Act
        IReadOnlyList<LibraryAlbum> headers = await repo.GetAlbumHeadersAsync();

        // Assert
        Assert.Equal(3, headers.Count);
        Assert.All(headers, h => Assert.Empty(h.Tracks));
        Assert.Contains(headers, h => h.Id == 2 && h.Name == "Second Sounds" && h.GenreName == "Jazz");
    }

    [Fact(DisplayName = "record_updates_music_file_and_album_name_and_nothing_else")]
    public async Task RecordAsync_UpdatesMusicFileAndName_KeepsIdentityAndHistory()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        fixture.Connection.Execute("UPDATE Tracks SET listenCount = 7, score = 4 WHERE id = 1");
        string fileDateBefore = fixture.Connection.ExecuteScalar<string>("SELECT fileDate FROM Tracks WHERE id = 1")!;
        LibraryAlbum album = (await repo.GetAlbumAsync(1))!;
        LibraryTrack track = album.Tracks.Single(t => t.Id == 1);
        ReplaceAlbumPlan plan = CreatePlan(album, "Renamed", Replace(track, "/lib/new1.flac"));

        // Act
        await repo.RecordAsync(plan);

        // Assert
        Assert.Equal("/lib/new1.flac", fixture.Connection.ExecuteScalar<string>("SELECT musicFile FROM Tracks WHERE id = 1"));
        Assert.Equal("/f2", fixture.Connection.ExecuteScalar<string>("SELECT musicFile FROM Tracks WHERE id = 2"));
        Assert.Equal("Renamed", fixture.Connection.ExecuteScalar<string>("SELECT name FROM Albums WHERE id = 1"));
        Assert.Equal(3, fixture.Connection.ExecuteScalar<int>("SELECT COUNT(*) FROM Albums"));
        Assert.Equal(3, fixture.Connection.ExecuteScalar<int>("SELECT COUNT(*) FROM Tracks"));
        Assert.Equal(7, fixture.Connection.ExecuteScalar<int>("SELECT listenCount FROM Tracks WHERE id = 1"));
        Assert.Equal(4, fixture.Connection.ExecuteScalar<int>("SELECT score FROM Tracks WHERE id = 1"));
        Assert.Equal(fileDateBefore, fixture.Connection.ExecuteScalar<string>("SELECT fileDate FROM Tracks WHERE id = 1"));
        Assert.Equal(Now.UtcDateTime, DateTime.Parse(fixture.Connection.ExecuteScalar<string>("SELECT editDate FROM Albums WHERE id = 1")!, null, System.Globalization.DateTimeStyles.AdjustToUniversal));
    }

    [Fact(DisplayName = "record_deletes_the_removed_tracks_their_playlist_entries_and_recounts_the_album")]
    public async Task RecordAsync_RemovedTracks_AreDeletedAndCountersRecounted()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        long playlistId = fixture.Connection.ExecuteScalar<long>(
            "INSERT INTO Playlists(name, picture, trackMaximum, durationMaximum, trackCount, duration, groupsJson, type, creatDate) VALUES ('p', '', 0, 0, 2, 380, '', 0, @now); SELECT last_insert_rowid();",
            new { now = Now.UtcDateTime });
        fixture.Connection.Execute(
            "INSERT INTO PlaylistTracks(playlistId, trackId, position, listened, creatDate) VALUES (@playlistId, 1, 1, 0, @now), (@playlistId, 2, 2, 0, @now)",
            new { playlistId, now = Now.UtcDateTime });
        LibraryAlbum album = (await repo.GetAlbumAsync(1))!;
        LibraryTrack kept = album.Tracks.Single(t => t.Id == 1);
        LibraryTrack removed = album.Tracks.Single(t => t.Id == 2);
        ReplaceAlbumPlan plan = CreatePlan(album, album.Name, Replace(kept, "/lib/new1.flac")) with { ReplacesWholeAlbum = true, RemovedTracks = [removed] };

        // Act
        await repo.RecordAsync(plan);

        // Assert
        Assert.Equal(0, fixture.Connection.ExecuteScalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = 2"));
        Assert.Equal("/lib/new1.flac", fixture.Connection.ExecuteScalar<string>("SELECT musicFile FROM Tracks WHERE id = 1"));
        Assert.Equal([1L], fixture.Connection.Query<long>("SELECT trackId FROM PlaylistTracks WHERE playlistId = @playlistId", new { playlistId }));
        Assert.Equal(1, fixture.Connection.ExecuteScalar<int>("SELECT trackCount FROM Playlists WHERE id = @playlistId", new { playlistId }));
        Assert.Equal(1, fixture.Connection.ExecuteScalar<int>("SELECT trackCount FROM Albums WHERE id = 1"));
        Assert.Equal(180, fixture.Connection.ExecuteScalar<int>("SELECT duration FROM Albums WHERE id = 1"));
    }

    [Fact(DisplayName = "record_rolls_back_when_a_removed_track_is_already_gone")]
    public async Task RecordAsync_RemovedTrackMissing_RollsBack()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        LibraryAlbum album = (await repo.GetAlbumAsync(1))!;
        LibraryTrack kept = album.Tracks.Single(t => t.Id == 1);
        LibraryTrack ghost = new(999, "ghost", 9, 100, 128, "/ghost", "Artist A", null);
        ReplaceAlbumPlan plan = CreatePlan(album, album.Name, Replace(kept, "/lib/new1.flac")) with { ReplacesWholeAlbum = true, RemovedTracks = [ghost] };

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.RecordAsync(plan));

        // Assert
        Assert.Equal("/f1", fixture.Connection.ExecuteScalar<string>("SELECT musicFile FROM Tracks WHERE id = 1"));
    }

    [Fact(DisplayName = "record_with_an_unchanged_name_leaves_the_album_row_alone")]
    public async Task RecordAsync_UnchangedName_DoesNotTouchTheAlbum()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        LibraryAlbum album = (await repo.GetAlbumAsync(1))!;
        ReplaceAlbumPlan plan = CreatePlan(album, album.Name, Replace(album.Tracks[0], "/lib/new.flac"));

        // Act
        await repo.RecordAsync(plan);

        // Assert
        Assert.Null(fixture.Connection.ExecuteScalar<string>("SELECT editDate FROM Albums WHERE id = 1"));
    }

    [Theory(DisplayName = "record_clears_the_dominant_color_only_when_the_rip_cover_is_copied")]
    [InlineData(true, null)]
    [InlineData(false, 42L)]
    public async Task RecordAsync_CoverCopied_ClearsTheDominantColor(bool copyCover, long? expected)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        fixture.Connection.Execute("UPDATE Albums SET pictureDominantColor = 42 WHERE id = 1");
        LibraryAlbum album = (await repo.GetAlbumAsync(1))!;
        ReplaceAlbumPlan plan = CreatePlan(album, album.Name, Replace(album.Tracks[0], "/lib/new.flac")) with
        {
            Cover = copyCover ? new CoverCopy("/rip/cover.jpg", "/lib") : null
        };

        // Act
        await repo.RecordAsync(plan);

        // Assert
        Assert.Equal(expected, fixture.Connection.ExecuteScalar<long?>("SELECT pictureDominantColor FROM Albums WHERE id = 1"));
    }

    [Fact(DisplayName = "record_rolls_back_everything_when_a_track_is_missing")]
    public async Task RecordAsync_MissingTrack_ThrowsAndRollsBack()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);
        LibraryAlbum album = (await repo.GetAlbumAsync(1))!;
        LibraryTrack missing = new(999, "x", 1, 1, 1, "/missing", "Artist A", null);
        ReplaceAlbumPlan plan = CreatePlan(album, "Renamed", Replace(album.Tracks[0], "/lib/new.flac"), Replace(missing, "/lib/other.flac"));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.RecordAsync(plan));
        Assert.Equal("/f2", fixture.Connection.ExecuteScalar<string>("SELECT musicFile FROM Tracks WHERE id = 2"));
        Assert.Equal("The First Album", fixture.Connection.ExecuteScalar<string>("SELECT name FROM Albums WHERE id = 1"));
    }

    [Theory(DisplayName = "album_name_taken_compares_the_index_key_among_the_albums_of_the_artist")]
    [InlineData("second sounds", true)]
    [InlineData("SECOND SOUNDS", true)]
    [InlineData("Another Album", false)]
    [InlineData("Brand New", false)]
    public async Task IsAlbumNameTakenAsync_ComparesSameArtistAlbumsOnly(string name, bool expected)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);

        // Act
        bool taken = await repo.IsAlbumNameTakenAsync(1, name);

        // Assert
        Assert.Equal(expected, taken);
    }

    [Fact(DisplayName = "album_name_taken_ignores_the_album_itself")]
    public async Task IsAlbumNameTakenAsync_OwnName_IsNotTaken()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        AlbumReplacementRepository repo = CreateRepository(fixture);

        // Act
        bool taken = await repo.IsAlbumNameTakenAsync(1, "the first album");

        // Assert
        Assert.False(taken);
    }
}