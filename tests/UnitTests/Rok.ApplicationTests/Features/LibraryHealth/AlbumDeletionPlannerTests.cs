using Rok.Application.Features.LibraryHealth.Deletion;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class AlbumDeletionPlannerTests
{
    private const string Library = "D:\\Music";

    private static AlbumTrackFile Track(long id, string path)
    {
        return new AlbumTrackFile(id, path, 1000);
    }

    private static DiskFile File(string path, long size = 1000)
    {
        return new DiskFile(path, size);
    }

    private static Dictionary<string, IReadOnlyList<DiskFile>> Disk(params (string Folder, DiskFile[] Files)[] folders)
    {
        return folders.ToDictionary(folder => folder.Folder, folder => (IReadOnlyList<DiskFile>)folder.Files);
    }

    [Fact(DisplayName = "album_alone_in_its_folder_sends_the_folder")]
    public void Plan_AlbumAloneInFolder_SendsFolderWithAnnexes()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3"), Track(2, "D:\\Music\\Album\\02.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\02.mp3"), File("D:\\Music\\Album\\cover.jpg", 500), File("D:\\Music\\Album\\album.cue", 10), File("D:\\Music\\Album\\rip.log", 20)]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.Folder, target.Kind);
        Assert.Equal("D:\\Music\\Album", target.Path);
        Assert.Equal(5, plan.FileCount);
        Assert.Equal(2530, plan.TotalSize);
        Assert.Equal([1L, 2L], plan.TrackIds);
    }

    [Fact(DisplayName = "folder_shared_with_another_album_sends_only_the_tracks")]
    public void Plan_FolderSharedWithAnotherAlbum_SendsTrackFiles()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Mixed\\01.mp3"), Track(2, "D:\\Music\\Mixed\\02.mp3") };
        var disk = Disk(("D:\\Music\\Mixed", [File("D:\\Music\\Mixed\\01.mp3"), File("D:\\Music\\Mixed\\02.mp3"), File("D:\\Music\\Mixed\\other.mp3")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        Assert.All(plan.Targets, target => Assert.Equal(EDeletionTargetKind.File, target.Kind));
        Assert.Equal(["D:\\Music\\Mixed\\01.mp3", "D:\\Music\\Mixed\\02.mp3"], plan.Targets.Select(target => target.Path));
        Assert.Equal(2, plan.FileCount);
    }

    [Fact(DisplayName = "audio_file_not_in_database_keeps_the_folder")]
    public void Plan_UnknownAudioFileInFolder_SendsTrackFiles()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\bonus.mp3")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.File, target.Kind);
        Assert.Equal("D:\\Music\\Album\\01.mp3", target.Path);
    }

    [Theory(DisplayName = "known_unsupported_audio_keeps_the_folder")]
    [InlineData("live.ape")]
    [InlineData("live.ogg")]
    [InlineData("live.opus")]
    [InlineData("live.wv")]
    public void Plan_KnownUnsupportedAudioInFolder_SendsTrackFiles(string foreignFile)
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\" + foreignFile)]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        Assert.Equal(EDeletionTargetKind.File, Assert.Single(plan.Targets).Kind);
    }

    [Theory(DisplayName = "unknown_file_in_folder_keeps_the_folder")]
    [InlineData("movie.mkv")]
    [InlineData("booklet.pdf")]
    [InlineData("rip.dsf")]
    [InlineData("README")]
    public void Plan_UnknownFileInFolder_SendsTrackFiles(string foreignFile)
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\" + foreignFile)]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.File, target.Kind);
        Assert.Equal("D:\\Music\\Album\\01.mp3", target.Path);
    }

    [Fact(DisplayName = "subfolder_with_unknown_document_keeps_the_folder")]
    public void Plan_SubfolderWithDocument_SendsTrackFiles()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\Scans\\notes.docx")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.File, target.Kind);
        Assert.Equal("D:\\Music\\Album\\01.mp3", target.Path);
    }

    [Fact(DisplayName = "folder_with_only_known_annexes_sends_the_folder")]
    public void Plan_OnlyKnownAnnexes_SendsFolder()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\COVER.JPG"), File("D:\\Music\\Album\\a.cue"), File("D:\\Music\\Album\\a.log"), File("D:\\Music\\Album\\desktop.ini"), File("D:\\Music\\Album\\Thumbs.db"), File("D:\\Music\\Album\\.DS_Store")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.Folder, target.Kind);
        Assert.Equal(7, plan.FileCount);
    }

    [Fact(DisplayName = "album_on_cd1_cd2_with_video_in_parent_sends_both_cd_folders")]
    public void Plan_DiscFoldersWithVideoInParent_SendsBothDiscFolders()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\CD1\\01.flac"), Track(2, "D:\\Music\\Album\\CD2\\01.flac") };
        var disk = Disk(
            ("D:\\Music\\Album", [File("D:\\Music\\Album\\CD1\\01.flac"), File("D:\\Music\\Album\\CD2\\01.flac"), File("D:\\Music\\Album\\clip.mp4")]),
            ("D:\\Music\\Album\\CD1", [File("D:\\Music\\Album\\CD1\\01.flac")]),
            ("D:\\Music\\Album\\CD2", [File("D:\\Music\\Album\\CD2\\01.flac")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        Assert.All(plan.Targets, target => Assert.Equal(EDeletionTargetKind.Folder, target.Kind));
        Assert.Equal(["D:\\Music\\Album\\CD1", "D:\\Music\\Album\\CD2"], plan.Targets.Select(target => target.Path));
    }

    [Fact(DisplayName = "subfolder_with_foreign_audio_keeps_the_folder")]
    public void Plan_SubfolderWithForeignAudio_SendsTrackFiles()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\Other\\x.flac")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.File, target.Kind);
        Assert.Equal("D:\\Music\\Album\\01.mp3", target.Path);
    }

    [Fact(DisplayName = "album_on_cd1_cd2_sends_the_parent_when_only_annexes_remain")]
    public void Plan_DiscFoldersWithOnlyAnnexesInParent_SendsParent()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\CD1\\01.flac"), Track(2, "D:\\Music\\Album\\CD2\\01.flac") };
        var disk = Disk(
            ("D:\\Music\\Album", [File("D:\\Music\\Album\\CD1\\01.flac"), File("D:\\Music\\Album\\CD2\\01.flac"), File("D:\\Music\\Album\\cover.jpg", 100)]),
            ("D:\\Music\\Album\\CD1", [File("D:\\Music\\Album\\CD1\\01.flac")]),
            ("D:\\Music\\Album\\CD2", [File("D:\\Music\\Album\\CD2\\01.flac")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.Folder, target.Kind);
        Assert.Equal("D:\\Music\\Album", target.Path);
        Assert.Equal(3, plan.FileCount);
    }

    [Fact(DisplayName = "album_on_cd1_cd2_with_foreign_audio_in_parent_sends_both_cd_folders")]
    public void Plan_DiscFoldersWithForeignAudioInParent_SendsBothDiscFolders()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\CD1\\01.flac"), Track(2, "D:\\Music\\Album\\CD2\\01.flac") };
        var disk = Disk(
            ("D:\\Music\\Album", [File("D:\\Music\\Album\\CD1\\01.flac"), File("D:\\Music\\Album\\CD2\\01.flac"), File("D:\\Music\\Album\\single.mp3")]),
            ("D:\\Music\\Album\\CD1", [File("D:\\Music\\Album\\CD1\\01.flac")]),
            ("D:\\Music\\Album\\CD2", [File("D:\\Music\\Album\\CD2\\01.flac")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        Assert.All(plan.Targets, target => Assert.Equal(EDeletionTargetKind.Folder, target.Kind));
        Assert.Equal(["D:\\Music\\Album\\CD1", "D:\\Music\\Album\\CD2"], plan.Targets.Select(target => target.Path));
    }

    [Theory(DisplayName = "album_in_library_root_never_sends_the_root")]
    [InlineData("D:\\Music", "D:\\Music")]
    [InlineData("D:\\", "D:\\Other")]
    public void Plan_AlbumInRootFolder_SendsTrackFilesOnly(string folder, string root)
    {
        // Arrange
        var path = Path.Combine(folder, "01.mp3");
        var tracks = new[] { Track(1, path) };
        var disk = Disk((folder, [File(path)]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [root]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.File, target.Kind);
        Assert.Equal(path, target.Path);
    }

    [Fact(DisplayName = "folder_above_a_library_root_is_never_sent")]
    public void Plan_FolderAboveLibraryRoot_SendsTrackFilesOnly()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\01.mp3") };
        var disk = Disk(("D:\\Music", [File("D:\\Music\\01.mp3")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, ["D:\\Music\\Rock"]);

        // Assert
        Assert.Equal(EDeletionTargetKind.File, Assert.Single(plan.Targets).Kind);
    }

    [Fact(DisplayName = "folder_missing_from_the_disk_listing_is_never_sent")]
    public void Plan_FolderNotListed_SendsTrackFilesWithDatabaseSize()
    {
        // Arrange
        var tracks = new[] { new AlbumTrackFile(1, "D:\\Music\\Album\\01.mp3", 4242) };

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, Disk(), [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal(EDeletionTargetKind.File, target.Kind);
        Assert.Equal(4242, target.Size);
    }

    [Fact(DisplayName = "without_library_roots_no_folder_is_ever_sent")]
    public void Plan_NoLibraryRoots_SendsTrackFilesOnly()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3"), Track(2, "D:\\Music\\Album\\02.mp3") };
        var disk = Disk(("D:\\Music\\Album", [File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\02.mp3")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, []);

        // Assert
        Assert.Equal(2, plan.Targets.Count);
        Assert.All(plan.Targets, target => Assert.Equal(EDeletionTargetKind.File, target.Kind));
    }

    [Fact(DisplayName = "file_targets_use_the_normalized_full_path")]
    public void Plan_TrackPathWithForwardSlashes_NormalizesFileTarget()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:/Music/Mixed/01.mp3") };
        var disk = Disk(("D:\\Music\\Mixed", [File("D:\\Music\\Mixed\\01.mp3"), File("D:\\Music\\Mixed\\other.mp3")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        Assert.Equal("D:\\Music\\Mixed\\01.mp3", Assert.Single(plan.Targets).Path);
    }

    [Fact(DisplayName = "nested_folder_targets_are_reduced_to_the_outer_folder")]
    public void Plan_FolderAndSubfolderBothOwned_SendsOuterFolderOnce()
    {
        // Arrange
        var tracks = new[] { Track(1, "D:\\Music\\Album\\01.mp3"), Track(2, "D:\\Music\\Album\\CD1\\02.mp3") };
        var all = new[] { File("D:\\Music\\Album\\01.mp3"), File("D:\\Music\\Album\\CD1\\02.mp3") };
        var disk = Disk(("D:\\Music\\Album", all), ("D:\\Music\\Album\\CD1", [File("D:\\Music\\Album\\CD1\\02.mp3")]));

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, disk, [Library]);

        // Assert
        var target = Assert.Single(plan.Targets);
        Assert.Equal("D:\\Music\\Album", target.Path);
        Assert.Equal(2, plan.FileCount);
    }

    [Fact(DisplayName = "tracks_without_path_are_ignored_and_empty_album_gives_empty_plan")]
    public void Plan_TracksWithoutPath_GivesEmptyPlan()
    {
        // Arrange
        var tracks = new[] { Track(1, string.Empty), Track(2, "  ") };

        // Act
        var plan = AlbumDeletionPlanner.Plan(tracks, Disk(), [Library]);

        // Assert
        Assert.Empty(plan.Targets);
        Assert.Empty(plan.TrackIds);
        Assert.Equal(0, plan.FileCount);
    }

    [Fact(DisplayName = "candidate_folders_add_the_common_parent_of_disc_folders")]
    public void CandidateFolders_DiscFolders_AddsCommonParent()
    {
        // Arrange / Act
        var folders = AlbumDeletionPlanner.CandidateFolders(["D:\\Music\\Album\\CD1\\01.flac", "D:\\Music\\Album\\CD2\\01.flac"]);

        // Assert
        Assert.Equal(["D:\\Music\\Album", "D:\\Music\\Album\\CD1", "D:\\Music\\Album\\CD2"], folders);
    }

    [Fact(DisplayName = "candidate_folders_of_a_single_folder_is_that_folder")]
    public void CandidateFolders_SingleFolder_ReturnsIt()
    {
        // Arrange / Act
        var folders = AlbumDeletionPlanner.CandidateFolders(["D:\\Music\\Album\\01.mp3", "D:\\Music\\Album\\02.mp3"]);

        // Assert
        Assert.Equal(["D:\\Music\\Album"], folders);
    }

    [Theory(DisplayName = "is_inside_library_matches_roots_and_their_descendants_only")]
    [InlineData("D:\\Music", true)]
    [InlineData("D:\\Music\\Album\\01.mp3", true)]
    [InlineData("d:\\music\\album", true)]
    [InlineData("D:\\MusicOther\\Album", false)]
    [InlineData("D:\\", false)]
    public void IsInsideLibrary_Path_MatchesExpectation(string path, bool expected)
    {
        // Arrange / Act
        var inside = AlbumDeletionPlanner.IsInsideLibrary(path, [Library]);

        // Assert
        Assert.Equal(expected, inside);
    }
}