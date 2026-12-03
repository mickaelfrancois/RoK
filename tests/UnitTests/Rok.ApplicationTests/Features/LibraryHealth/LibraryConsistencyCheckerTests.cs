using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class LibraryConsistencyCheckerTests
{
    private static HealthTrackRow Track(long id, long? albumId, string file = "D:\\Music\\Album\\01.mp3")
    {
        return new HealthTrackRow(id, "Title " + id, 1, "Artist", albumId, "Album", false, false, false, false, 200, file, 320, 1000, 44100, 16, 1, 1);
    }

    private static HealthAlbumRow Album(long id, int trackCount, string name = "Album")
    {
        return new HealthAlbumRow(id, name, "D:\\Music\\Album", 2000, 1, 1, "Artist", trackCount);
    }

    [Fact(DisplayName = "album_with_the_right_count_is_not_reported")]
    public void FindTrackCountMismatches_RightCount_ReportsNothing()
    {
        // Arrange / Act
        var mismatches = LibraryConsistencyChecker.FindTrackCountMismatches([Album(1, 2)], [Track(1, 1), Track(2, 1)]);

        // Assert
        Assert.Empty(mismatches);
    }

    [Fact(DisplayName = "album_with_a_stale_count_is_reported_with_both_counts")]
    public void FindTrackCountMismatches_StaleCount_IsReported()
    {
        // Arrange / Act
        var mismatches = LibraryConsistencyChecker.FindTrackCountMismatches([Album(1, 14)], [Track(1, 1), Track(2, 1), Track(3, null)]);

        // Assert
        var mismatch = Assert.Single(mismatches);
        Assert.Equal(14, mismatch.StoredCount);
        Assert.Equal(2, mismatch.ActualCount);
        Assert.Equal("D:\\Music\\Album", mismatch.AlbumPath);
    }

    [Fact(DisplayName = "album_left_without_tracks_is_reported_with_zero")]
    public void FindTrackCountMismatches_NoTrack_IsReportedWithZero()
    {
        // Arrange / Act
        var mismatches = LibraryConsistencyChecker.FindTrackCountMismatches([Album(1, 3)], []);

        // Assert
        Assert.Equal(0, Assert.Single(mismatches).ActualCount);
    }

    [Fact(DisplayName = "mismatches_are_sorted_by_album_name")]
    public void FindTrackCountMismatches_SortsByName()
    {
        // Arrange / Act
        var mismatches = LibraryConsistencyChecker.FindTrackCountMismatches([Album(1, 5, "war eternal"), Album(2, 5, "Cursum perficio")], []);

        // Assert
        Assert.Equal(["Cursum perficio", "war eternal"], mismatches.Select(m => m.Name));
    }

    [Fact(DisplayName = "track_whose_file_is_gone_is_reported")]
    public void FindMissingFiles_FileGone_IsReported()
    {
        // Arrange / Act
        var missing = LibraryConsistencyChecker.FindMissingFiles([Track(1, 1)], _ => false, _ => true);

        // Assert
        var file = Assert.Single(missing);
        Assert.Equal(1, file.TrackId);
        Assert.Equal("D:\\Music\\Album\\01.mp3", file.Path);
    }

    [Fact(DisplayName = "track_whose_file_exists_is_not_reported")]
    public void FindMissingFiles_FileThere_ReportsNothing()
    {
        // Arrange / Act
        var missing = LibraryConsistencyChecker.FindMissingFiles([Track(1, 1)], _ => true, _ => true);

        // Assert
        Assert.Empty(missing);
    }

    [Fact(DisplayName = "tracks_of_an_unreachable_music_folder_are_never_reported")]
    public void FindMissingFiles_UnreachableFolder_ReportsNothing()
    {
        // Arrange
        var checkedFolders = new List<string>();

        // Act
        var missing = LibraryConsistencyChecker.FindMissingFiles(
            [Track(1, 1), Track(2, 1, "D:\\Music\\Other\\02.mp3")],
            _ => false,
            folder =>
            {
                checkedFolders.Add(folder);
                return false;
            });

        // Assert
        Assert.Empty(missing);
        Assert.Equal(["D:\\Music"], checkedFolders);
    }

    [Theory(DisplayName = "music_folder_is_the_first_folder_under_the_root")]
    [InlineData("D:\\Music\\Artist\\01.mp3", "D:\\Music")]
    [InlineData("D:\\01.mp3", "D:\\")]
    [InlineData("\\\\nas\\share\\Music\\01.mp3", "\\\\nas\\share\\Music")]
    public void IsReachable_ChecksTheFirstFolderUnderTheRoot(string path, string expected)
    {
        // Arrange
        string? checkedFolder = null;

        // Act
        LibraryConsistencyChecker.IsReachable(path, folder =>
        {
            checkedFolder = folder;
            return true;
        });

        // Assert
        Assert.Equal(expected, checkedFolder);
    }

    [Fact(DisplayName = "relative_path_is_never_reachable")]
    public void IsReachable_RelativePath_IsFalse()
    {
        // Arrange / Act
        var reachable = LibraryConsistencyChecker.IsReachable("Music\\01.mp3", _ => true);

        // Assert
        Assert.False(reachable);
    }
}