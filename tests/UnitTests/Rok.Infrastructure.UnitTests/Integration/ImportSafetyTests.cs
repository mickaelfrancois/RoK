using Moq;
using Rok.Application.Dto;

namespace Rok.Infrastructure.UnitTests.Integration;

/// <summary>
/// Runs the real library import and checks that it never wipes the library when the library cannot be read, and that the clean step keeps the database consistent.
/// </summary>
public sealed class ImportSafetyTests
{
    [Fact(DisplayName = "import_does_not_delete_the_library_when_the_token_resolves_to_no_folder")]
    public async Task Import_TokenResolvesToNoFolder_ShouldKeepEveryTrack()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long removedTrackId = harness.TrackId(AlbumTagWriteHarness.FirstFile);
        harness.DeleteFile(AlbumTagWriteHarness.FirstFile);
        harness.AddUnresolvedToken();

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @removedTrackId", new { removedTrackId }));
    }

    [Fact(DisplayName = "import_keeps_the_tracks_of_a_denied_folder_and_still_cleans_the_rest_of_the_library")]
    public async Task Import_SubFolderAccessDenied_ShouldKeepItsTracksAndCleanTheOthers()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        harness.AddFile("denied", "d1-track", "Denied Album", "Denied Artist", AlbumTagWriteHarness.OldGenre, 2020);
        harness.AddFile(Path.Combine("denied", "CD1"), "d2-track", "Denied Album", "Denied Artist", AlbumTagWriteHarness.OldGenre, 2020);
        harness.AddFile("denied too", "s1-track", "Sibling Album", "Sibling Artist", AlbumTagWriteHarness.OldGenre, 2020);
        await harness.ImportTwiceAsync();
        long deniedId = harness.TrackId("d1-track");
        long nestedId = harness.TrackId("d2-track");
        long removedId = harness.TrackId("s1-track");
        harness.DeleteFile("s1-track");
        harness.DenyListing("denied");

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.Equal(1, statistics.TracksDeleted);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @removedId", new { removedId }));
        Assert.Equal(2, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id IN (@deniedId, @nestedId)", new { deniedId, nestedId }));
    }

    [Fact(DisplayName = "import_reports_denied_folders_once_and_without_exception")]
    public async Task Import_SeveralSubFoldersDenied_ShouldSendOneEventAndNoException()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        harness.AddFile("denied 1", "d1-track", "Denied Album 1", "Denied Artist", AlbumTagWriteHarness.OldGenre, 2020);
        harness.AddFile("denied 2", "d2-track", "Denied Album 2", "Denied Artist", AlbumTagWriteHarness.OldGenre, 2020);
        harness.DenyListing("denied 1");
        harness.DenyListing("denied 2");

        // Act
        await harness.ImportAsync();

        // Assert
        harness.Telemetry.Verify(t => t.CaptureEventAsync("import", "inaccessible_folder", null), Times.Once);
        harness.Telemetry.Verify(t => t.CaptureExceptionAsync(It.IsAny<Exception>()), Times.Never);
    }

    [Fact(DisplayName = "import_does_not_clean_the_library_when_a_root_folder_is_denied")]
    public async Task Import_RootAccessDenied_ShouldSkipTheCleanStep()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        int before = harness.Scalar<int>("SELECT COUNT(*) FROM Tracks");
        harness.DeleteFile(AlbumTagWriteHarness.FirstFile);
        harness.DenyListing(string.Empty);

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.True(before > 0);
        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(before, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks"));
        harness.Telemetry.Verify(t => t.CaptureExceptionAsync(It.IsAny<UnauthorizedAccessException>()), Times.AtLeastOnce);
    }

    [Fact(DisplayName = "import_keeps_the_track_of_a_file_whose_properties_cannot_be_read")]
    public async Task Import_FileUnreadable_ShouldKeepItsTrack()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long heldTrackId = harness.TrackId(AlbumTagWriteHarness.FirstFile);
        harness.FailBasicPropertiesOf(AlbumTagWriteHarness.FirstFile);

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @heldTrackId", new { heldTrackId }));
    }

    [Fact(DisplayName = "import_still_updates_the_statistics_and_skips_the_clean_when_cancelled")]
    public async Task Import_Cancelled_ShouldUpdateStatisticsAndSkipTheClean()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long removedTrackId = harness.TrackId(AlbumTagWriteHarness.FirstFile);
        harness.DeleteFile(AlbumTagWriteHarness.FirstFile);
        harness.AddFile("fresh", "f1-track", "Fresh Album", "Fresh Artist", AlbumTagWriteHarness.OldGenre, 2020);
        using CancellationTokenSource cancellation = new();
        harness.OnProgress = cancellation.Cancel;

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync(cancellation.Token);

        // Assert
        long freshAlbumId = harness.AlbumIdOf("f1-track");

        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @removedTrackId", new { removedTrackId }));
        Assert.Equal(1, harness.Scalar<int>("SELECT trackCount FROM Albums WHERE id = @freshAlbumId", new { freshAlbumId }));
    }

    [Fact(DisplayName = "import_does_not_clean_the_library_when_one_root_folder_is_missing")]
    public async Task Import_OneRootMissing_ShouldSkipTheCleanStep()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long removedTrackId = harness.TrackId(AlbumTagWriteHarness.FirstFile);
        harness.DeleteFile(AlbumTagWriteHarness.FirstFile);
        harness.ResolvedPaths = [harness.MissingRoot, harness.LibraryRoot];

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @removedTrackId", new { removedTrackId }));
    }

    [Fact(DisplayName = "import_refreshes_counters_and_playlists_when_a_file_is_removed_from_disk")]
    public async Task Import_FileRemoved_ShouldDeleteTrackPlaylistRowsAndRefreshCounters()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long removedId = harness.TrackId(AlbumTagWriteHarness.FirstFile);
        long keptId = harness.TrackId(AlbumTagWriteHarness.SecondFile);
        long albumId = harness.AlbumIdOf(AlbumTagWriteHarness.FirstFile);
        long artistId = harness.ArtistId(AlbumTagWriteHarness.OldArtist);
        long genreId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long playlistId = harness.Scalar<long>("INSERT INTO Playlists(name, type, creatDate, trackCount, duration) VALUES ('P', 0, '2026-01-01', 2, 10); SELECT last_insert_rowid();");
        harness.Execute("INSERT INTO PlaylistTracks(playlistId, trackId, position, listened, creatDate) VALUES (@playlistId, @removedId, 1, 0, '2026-01-01'), (@playlistId, @keptId, 2, 0, '2026-01-01')", new { playlistId, removedId, keptId });
        int albumTracksBefore = harness.Scalar<int>("SELECT trackCount FROM Albums WHERE id = @albumId", new { albumId });
        int artistTracksBefore = harness.Scalar<int>("SELECT trackCount FROM Artists WHERE id = @artistId", new { artistId });
        long genreSecondsBefore = harness.Scalar<long>("SELECT totalDurationSeconds FROM Genres WHERE id = @genreId", new { genreId });
        long removedDuration = harness.Scalar<long>("SELECT duration FROM Tracks WHERE id = @removedId", new { removedId });
        harness.DeleteFile(AlbumTagWriteHarness.FirstFile);

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.Equal(1, statistics.TracksDeleted);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM PlaylistTracks WHERE trackId = @removedId", new { removedId }));
        Assert.Equal(1, harness.Scalar<int>("SELECT trackCount FROM Playlists WHERE id = @playlistId", new { playlistId }));
        Assert.Equal(albumTracksBefore - 1, harness.Scalar<int>("SELECT trackCount FROM Albums WHERE id = @albumId", new { albumId }));
        Assert.Equal(artistTracksBefore - 1, harness.Scalar<int>("SELECT trackCount FROM Artists WHERE id = @artistId", new { artistId }));
        Assert.Equal(genreSecondsBefore - removedDuration, harness.Scalar<long>("SELECT totalDurationSeconds FROM Genres WHERE id = @genreId", new { genreId }));
        harness.AssertCountersMatchTracks();
    }

    [Fact(DisplayName = "import_rolls_back_the_whole_clean_when_one_track_cannot_be_deleted")]
    public async Task Import_CleanFails_ShouldRollBackEveryTrackDeletion()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long firstId = harness.TrackId(AlbumTagWriteHarness.FirstFile);
        long secondId = harness.TrackId(AlbumTagWriteHarness.SecondFile);
        harness.Execute("CREATE TRIGGER refuse_second BEFORE DELETE ON Tracks WHEN old.id = " + secondId + " BEGIN SELECT RAISE(ABORT, 'refused'); END");
        harness.DeleteFile(AlbumTagWriteHarness.FirstFile);
        harness.DeleteFile(AlbumTagWriteHarness.SecondFile);

        // Act
        ImportStatisticsDto statistics = await harness.ImportAsync();

        // Assert
        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(2, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id IN (@firstId, @secondId)", new { firstId, secondId }));
    }

    [Fact(DisplayName = "rescan_writes_back_only_the_file_columns_and_keeps_listening_data_changed_meanwhile")]
    public async Task UpdateImportedFields_StaleCachedTrack_ShouldKeepListeningColumns()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long id = harness.TrackId(AlbumTagWriteHarness.FirstFile);

        // Act
        await harness.UpdateCachedTrackWhileListenedAsync(AlbumTagWriteHarness.FirstFile, "Retitled by the rescan");

        // Assert
        Assert.Equal("Retitled by the rescan", harness.Scalar<string>("SELECT title FROM Tracks WHERE id = @id", new { id }));
        Assert.Equal(5, harness.Scalar<int>("SELECT score FROM Tracks WHERE id = @id", new { id }));
        Assert.Equal(9, harness.Scalar<int>("SELECT listenCount FROM Tracks WHERE id = @id", new { id }));
        Assert.Equal(2, harness.Scalar<int>("SELECT skipCount FROM Tracks WHERE id = @id", new { id }));
        Assert.NotNull(harness.Scalar<string?>("SELECT lastListen FROM Tracks WHERE id = @id", new { id }));
        Assert.NotNull(harness.Scalar<string?>("SELECT getLyricsLastAttempt FROM Tracks WHERE id = @id", new { id }));
    }
}