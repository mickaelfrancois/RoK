using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class MovedAlbumFolderFinderTests
{
    private static HealthTrackRow Track(long albumId, string file)
    {
        return new HealthTrackRow(1, "Title", 1, "Artist", albumId, "Album", false, false, false, false, 200, file, 320, 1000, 44100, 16, 1, 1);
    }

    private static HealthAlbumRow Album(long id, string path)
    {
        return new HealthAlbumRow(id, "Album " + id, path, 2000, 1, 1, "Artist");
    }

    [Fact(DisplayName = "album_whose_tracks_are_in_its_folder_is_not_reported")]
    public void Find_TracksInFolder_ReportsNothing()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find([Album(1, "D:\\Music\\Album")], [Track(1, "D:\\Music\\Album\\01.mp3")], _ => true);

        // Assert
        Assert.Empty(moved);
    }

    [Fact(DisplayName = "tracks_in_disc_sub_folders_belong_to_the_album")]
    public void Find_TracksInDiscFolders_ReportsNothing()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find(
            [Album(1, "D:\\Music\\Album")],
            [Track(1, "D:\\Music\\Album\\CD1\\01.mp3"), Track(1, "D:\\Music\\Album\\CD2\\01.mp3")],
            _ => true);

        // Assert
        Assert.Empty(moved);
    }

    [Fact(DisplayName = "trailing_separator_and_case_do_not_matter")]
    public void Find_TrailingSeparatorAndCase_ReportsNothing()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find([Album(1, "D:\\music\\album\\")], [Track(1, "D:\\Music\\Album\\01.mp3")], _ => true);

        // Assert
        Assert.Empty(moved);
    }

    [Fact(DisplayName = "folder_with_a_longer_name_is_not_the_album_folder")]
    public void Find_SiblingWithLongerName_IsReported()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find([Album(1, "D:\\Music\\Album")], [Track(1, "D:\\Music\\Album 2\\01.mp3")], _ => true);

        // Assert
        var item = Assert.Single(moved);
        Assert.Equal("D:\\Music\\Album 2", item.NewFolder);
    }

    [Fact(DisplayName = "album_folder_still_on_disk_without_its_tracks_is_reported")]
    public void Find_OldFolderStillThere_IsReported()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find(
            [Album(1, "D:\\Music\\Kreator\\Gods of Violence\\Kreator - 2017 - Gods Of Violence (3CD)")],
            [Track(1, "D:\\Music\\Kreator\\Gods Of Violence\\01. Apocalypticon.flac")],
            _ => true);

        // Assert
        var item = Assert.Single(moved);
        Assert.Equal("D:\\Music\\Kreator\\Gods Of Violence", item.NewFolder);
    }

    [Fact(DisplayName = "tracks_spread_over_several_folders_get_no_proposal")]
    public void Find_TracksInSeveralFolders_HasNoNewFolder()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find(
            [Album(1, "D:\\Music\\Old")],
            [Track(1, "D:\\Music\\A\\01.mp3"), Track(1, "D:\\Music\\B\\02.mp3")],
            _ => true);

        // Assert
        Assert.Null(Assert.Single(moved).NewFolder);
    }

    [Fact(DisplayName = "folder_missing_on_disk_gets_no_proposal")]
    public void Find_TrackFolderMissing_HasNoNewFolder()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find([Album(1, "D:\\Music\\Old")], [Track(1, "D:\\Music\\New\\01.mp3")], _ => false);

        // Assert
        Assert.Null(Assert.Single(moved).NewFolder);
    }

    [Fact(DisplayName = "album_without_tracks_is_not_reported")]
    public void Find_AlbumWithoutTracks_ReportsNothing()
    {
        // Arrange / Act
        var moved = MovedAlbumFolderFinder.Find([Album(1, "D:\\Music\\Old")], [Track(2, "D:\\Music\\New\\01.mp3")], _ => true);

        // Assert
        Assert.Empty(moved);
    }
}