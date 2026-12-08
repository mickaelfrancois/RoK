using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.ApplicationTests.Features.LibraryHealth.Replace;

public class ReplaceAlbumPlannerTests
{
    private const string LibraryFolder = @"D:\Musique\band\album";
    private const string RipFolder = @"C:\Rips\Band\Album";

    private static RipFile Rip(string fileName, string title, int? number, int duration, int bitrate = 270_000, string album = "Album", string artist = "Band") =>
        new(Path.Combine(RipFolder, fileName), title, number, duration, bitrate, artist, album);

    private static LibraryTrack Track(long id, string fileName, string title, int? number, long duration, long bitrate = 128_000) =>
        new(id, title, number, duration, bitrate, Path.Combine(LibraryFolder, fileName), "band", "Metal");

    private static LibraryAlbum Album(params LibraryTrack[] tracks) => new(1, "album", "band", "Metal", false, tracks);

    private static ReplaceAlbumPlan Plan(IReadOnlyList<RipFile> rips, LibraryAlbum album, bool allowLower = false, Func<string, bool>? exists = null) =>
        ReplaceAlbumPlanner.Plan(RipFolder, rips, album, exists ?? (_ => false), allowLower);

    [Theory(DisplayName = "title_normalization_drops_ripper_decorations")]
    [InlineData("Shades of Grey (Live)", "shades of grey")]
    [InlineData("Victory (Reprise) [Live]", "victory reprise")]
    [InlineData("Resist [Explicit]", "resist")]
    [InlineData("German Lesson No.7 (Live)", "german lesson no 7")]
    [InlineData("German lesson #7", "german lesson no 7")]
    [InlineData("Gollum's Cry", "gollums cry")]
    [InlineData("Khazad-Dûm", "khazad dum")]
    public void NormalizeTitle_DropsDecorations(string title, string expected)
    {
        // Act
        string normalized = TitleMatcher.NormalizeTitle(title);

        // Assert
        Assert.Equal(expected, normalized);
    }

    [Theory(DisplayName = "clean_title_drops_every_bracketed_part_after_the_text")]
    [InlineData("Shades of Grey (Live)", "Shades of Grey")]
    [InlineData("Victory (Reprise) [Live]", "Victory")]
    [InlineData("Resist [Explicit]", "Resist")]
    [InlineData("New World Disorder [feat. Sticky Fingaz] [Explicit]", "New World Disorder")]
    [InlineData("6 In Tha Morning - 2020 [Bonus Track] (Unreleased Demo)", "6 In Tha Morning - 2020")]
    [InlineData("Live Wire", "Live Wire")]
    [InlineData("Alive (Remastered)", "Alive")]
    [InlineData("Enter Sandman (Remastered 2021)", "Enter Sandman")]
    [InlineData("Song (Live (2009))", "Song")]
    [InlineData("(Anesthesia) Pulling Teeth (Remastered)", "(Anesthesia) Pulling Teeth")]
    [InlineData("[Explicit]", "[Explicit]")]
    public void CleanTitle_DropsBracketedParts(string title, string expected)
    {
        // Act
        string cleaned = TitleMatcher.CleanTitle(title);

        // Assert
        Assert.Equal(expected, cleaned);
    }

    [Theory(DisplayName = "album_normalization_drops_trailing_editions")]
    [InlineData("No Holds Barred (Live in Europe)", "no holds barred")]
    [InlineData("Anywhere but Here (Deluxe Edition)", "anywhere but here")]
    [InlineData("Gravity [Explicit]", "gravity")]
    [InlineData("(What's the Story)", "whats the story")]
    public void NormalizeAlbum_DropsTrailingEditions(string album, string expected)
    {
        // Act
        string normalized = TitleMatcher.NormalizeAlbum(album);

        // Assert
        Assert.Equal(expected, normalized);
    }

    [Fact(DisplayName = "candidates_match_artist_and_album_without_decorations")]
    public void FindCandidates_MatchesArtistAndAlbum()
    {
        // Arrange
        RipFile[] rips = [Rip("01.mp3", "Resist", 1, 160, album: "New World Disorder [Explicit]", artist: "Biohazard")];
        LibraryAlbum wanted = new(10, "New world disorder", "Biohazard", "Punk", false, []);
        LibraryAlbum otherArtist = new(11, "New world disorder", "Someone", "Punk", false, []);
        LibraryAlbum otherAlbum = new(12, "Urban discipline", "Biohazard", "Punk", false, []);

        // Act
        IReadOnlyList<LibraryAlbum> candidates = ReplaceAlbumPlanner.FindCandidates(rips, [wanted, otherArtist, otherAlbum]);

        // Assert
        Assert.Equal([10L], candidates.Select(c => c.Id));
    }

    [Fact(DisplayName = "tracks_without_numbers_are_matched_by_title")]
    public void Plan_TracksWithoutNumbers_MatchByTitle()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - Shades of Grey (Live).mp3", "Shades of Grey (Live)", 1, 234), Rip("02 - Authority (Live).mp3", "Authority (Live)", 2, 136)];
        LibraryAlbum album = Album(Track(5, "authority.mp3", "Authority", 0, 136), Track(6, "shades of grey.mp3", "Shades of grey", 0, 234));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.Equal(2, plan.Replacements.Count);
        Assert.Equal(6, plan.Replacements.Single(r => r.Rip.Title.StartsWith("Shades", StringComparison.Ordinal)).Track.Id);
        Assert.Equal(Path.Combine(LibraryFolder, "01 - Shades of Grey (Live).mp3"), plan.Replacements.Single(r => r.Track.Id == 6).Destination);
        Assert.True(plan.CanApply);
    }

    [Fact(DisplayName = "same_numbers_from_another_album_in_the_folder_are_not_matched")]
    public void Plan_DuplicateNumbers_MatchByTitle()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - Resist.mp3", "Resist", 1, 163)];
        LibraryAlbum album = Album(Track(1, "01 - my life, my way.mp3", "My life, my way", 1, 253), Track(2, "01 - resist.mp3", "Resist", 1, 163));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.Equal(2, Assert.Single(plan.Replacements).Track.Id);
        Assert.Equal(1, Assert.Single(plan.KeptTracks).Id);
    }

    [Fact(DisplayName = "truncated_old_file_with_same_title_and_number_is_matched")]
    public void Plan_TruncatedOldFile_IsMatched()
    {
        // Arrange
        RipFile[] rips = [Rip("06 - Alone.mp3", "Alone", 6, 356)];
        LibraryAlbum album = Album(Track(1, "06 - alone.mp3", "Alone", 6, 152));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.Single(plan.Replacements);
        Assert.Empty(plan.Additions);
    }

    [Fact(DisplayName = "same_title_with_another_duration_and_number_is_not_matched")]
    public void Plan_SameTitleOtherRecording_IsNotMatched()
    {
        // Arrange
        RipFile[] rips = [Rip("09 - Intro.mp3", "Intro", 9, 300)];
        LibraryAlbum album = Album(Track(1, "01 - intro.mp3", "Intro", 1, 60));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.Empty(plan.Replacements);
        Assert.Single(plan.Additions);
        Assert.Single(plan.KeptTracks);
    }

    [Fact(DisplayName = "lower_bitrate_rip_is_skipped_unless_allowed")]
    public void Plan_LowerBitrate_SkippedUnlessAllowed()
    {
        // Arrange
        RipFile[] rips = [Rip("06 - Love Denied.mp3", "Love Denied", 6, 112, bitrate: 255_000)];
        LibraryAlbum album = Album(Track(1, "love denied.mp3", "Love denied", 0, 112, bitrate: 256_000));

        // Act
        ReplaceAlbumPlan skipped = Plan(rips, album);
        ReplaceAlbumPlan allowed = Plan(rips, album, allowLower: true);

        // Assert
        Assert.Empty(skipped.Replacements);
        Assert.Single(skipped.SkippedLowerQuality);
        Assert.Single(skipped.KeptTracks);
        Assert.Empty(skipped.Additions);
        Assert.True(Assert.Single(allowed.Replacements).IsLowerQuality);
    }

    [Fact(DisplayName = "destination_of_a_kept_track_blocks_the_album")]
    public void Plan_DestinationOfKeptTrack_Blocks()
    {
        // Arrange
        RipFile[] rips = [Rip("08 - Disbelief.mp3", "Something else", 8, 500)];
        LibraryAlbum album = Album(Track(1, "08 - Disbelief.mp3", "Disbelief", 8, 300));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.False(plan.CanApply);
        Assert.Contains(plan.Blockers, b => b.Kind == EReplaceBlocker.DestinationOccupied && b.Detail == "08 - Disbelief.mp3");
    }

    [Fact(DisplayName = "destination_equal_to_the_replaced_file_in_another_case_is_allowed")]
    public void Plan_CaseOnlyRename_IsAllowed()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - Sons of Riddermark.mp3", "Sons of Riddermark", 1, 300)];
        LibraryAlbum album = Album(Track(1, "01 - sons of riddermark.mp3", "Sons of riddermark", 1, 300));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album, exists: _ => true);

        // Assert
        Assert.True(plan.CanApply);
    }

    [Fact(DisplayName = "unknown_file_at_the_destination_blocks_the_album")]
    public void Plan_UnknownFileAtDestination_Blocks()
    {
        // Arrange
        RipFile[] rips = [Rip("02 - New.mp3", "New", 2, 200)];
        LibraryAlbum album = Album(Track(1, "01 - old.mp3", "Old", 1, 100));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album, exists: path => path.EndsWith("02 - New.mp3", StringComparison.Ordinal));

        // Assert
        Assert.False(plan.CanApply);
    }

    [Fact(DisplayName = "tracks_spread_over_several_folders_block_the_album")]
    public void Plan_SeveralFolders_Blocks()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100)];
        LibraryAlbum album = Album(
            Track(1, "01 - a.mp3", "A", 1, 100),
            new LibraryTrack(2, "B", 2, 100, 128_000, @"D:\Elsewhere\02 - b.mp3", "band", "Metal"));

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.False(plan.CanApply);
    }

    [Theory(DisplayName = "album_key_change_is_detected_beyond_letter_case")]
    [InlineData("Sword's Song", false)]
    [InlineData("Other Album", true)]
    public void Plan_AlbumKeyChange(string ripAlbum, bool expected)
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100, album: ripAlbum)];
        LibraryAlbum album = new(1, ripAlbum == "Sword's Song" ? "Sword's song" : "Album", "band", "Metal", false, [Track(1, "01 - a.mp3", "A", 1, 100)]);

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.Equal(expected, plan.AlbumKeyChanges);
        Assert.Equal(ripAlbum, plan.NewAlbumName);
    }

    [Fact(DisplayName = "keeping_the_library_album_name_needs_no_tag_on_kept_files")]
    public void WithAlbumName_Library_NoKeyChange()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100, album: "Other (Deluxe)")];
        ReplaceAlbumPlan plan = Plan(rips, Album(Track(1, "01 - a.mp3", "A", 1, 100)));

        // Act
        ReplaceAlbumPlan chosen = plan.WithAlbumName("album");

        // Assert
        Assert.True(plan.AlbumNameDiffers);
        Assert.Equal("album", chosen.NewAlbumName);
        Assert.Equal("Other", chosen.RipAlbumName);
        Assert.False(chosen.AlbumKeyChanges);
    }

    [Theory(DisplayName = "rip_album_name_drops_bracketed_parts")]
    [InlineData("Gravity [Explicit]", "Gravity")]
    [InlineData("Gravity (Clean)", "Gravity")]
    [InlineData("Kill 'Em All (Remastered)", "Kill 'Em All")]
    [InlineData("Stranger than Fiction (Deluxe Edition) [Remastered]", "Stranger than Fiction")]
    public void Plan_RipAlbumName_DropsMarkers(string ripAlbum, string expected)
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100, album: ripAlbum)];

        // Act
        ReplaceAlbumPlan plan = Plan(rips, Album(Track(1, "01 - a.mp3", "A", 1, 100)));

        // Assert
        Assert.Equal(expected, plan.RipAlbumName);
        Assert.Equal(expected, plan.NewAlbumName);
    }

    [Fact(DisplayName = "same_album_name_needs_no_choice")]
    public void Plan_SameAlbumName_NoChoice()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100, album: "album")];

        // Act
        ReplaceAlbumPlan plan = Plan(rips, Album(Track(1, "01 - a.mp3", "A", 1, 100)));

        // Assert
        Assert.False(plan.AlbumNameDiffers);
    }

    [Fact(DisplayName = "rip_album_name_differing_only_by_case_needs_no_choice_and_takes_the_rip_case")]
    public void Plan_AlbumNameCaseOnly_NoChoice()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100, album: "ALBUM [Explicit]")];

        // Act
        ReplaceAlbumPlan plan = Plan(rips, Album(Track(1, "01 - a.mp3", "A", 1, 100)));

        // Assert
        Assert.False(plan.AlbumNameDiffers);
        Assert.Equal("ALBUM", plan.NewAlbumName);
        Assert.False(plan.AlbumKeyChanges);
    }

    [Fact(DisplayName = "pending_artist_rename_blocks_the_album")]
    public void Plan_PendingArtistRename_Blocks()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - A.mp3", "A", 1, 100)];
        LibraryAlbum album = Album(Track(1, "01 - a.mp3", "A", 1, 100)) with { ArtistRenamePending = true };

        // Act
        ReplaceAlbumPlan plan = Plan(rips, album);

        // Assert
        Assert.False(plan.CanApply);
    }
}