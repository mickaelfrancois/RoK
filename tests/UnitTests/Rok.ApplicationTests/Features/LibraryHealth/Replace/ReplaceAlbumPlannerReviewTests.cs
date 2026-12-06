using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.ApplicationTests.Features.LibraryHealth.Replace;

public class ReplaceAlbumPlannerReviewTests
{
    private const string LibraryFolder = @"D:\Musique\band\album";
    private const string RipFolder = @"C:\Rips\Band\Album";

    private static RipFile Rip(string fileName, string title, int? number, int duration, int bitrate = 270_000) =>
        new(Path.Combine(RipFolder, fileName), title, number, duration, bitrate, "Band", "Album");

    private static LibraryTrack Track(long id, string fileName, string title, int? number, long duration, long bitrate = 128_000) =>
        new(id, title, number, duration, bitrate, Path.Combine(LibraryFolder, fileName), "band", "Metal");

    private static LibraryAlbum Album(params LibraryTrack[] tracks) => new(1, "album", "band", "Metal", false, tracks);

    private static ReplacePlanOptions Options(bool allowLower = false, Dictionary<long, string?>? forced = null, params string[] roots) =>
        new(allowLower, forced ?? [], roots);

    private static ReplaceAlbumPlan PlanWith(IReadOnlyList<RipFile> rips, LibraryAlbum album, ReplacePlanOptions options, string ripFolder = RipFolder) =>
        ReplaceAlbumPlanner.Plan(ripFolder, rips, album, _ => false, options);

    [Fact(DisplayName = "forced_pairing_replaces_the_automatic_pairing")]
    public void Plan_ForcedPairing_ReplacesAutomaticPair()
    {
        // Arrange
        RipFile alpha = Rip("01 - Alpha.mp3", "Alpha", 1, 100);
        RipFile beta = Rip("02 - Beta.mp3", "Beta", 2, 200);
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100), Track(2, "02 - beta.mp3", "Beta", 2, 200));

        // Act
        ReplaceAlbumPlan plan = PlanWith([alpha, beta], album, Options(forced: new() { [1] = beta.Path }));

        // Assert
        TrackReplacement replacement = Assert.Single(plan.Replacements);
        Assert.Equal(beta, replacement.Rip);
        Assert.Equal(1, replacement.Track.Id);
        Assert.Equal(alpha, Assert.Single(plan.Additions).Rip);
        Assert.Equal(2, Assert.Single(plan.KeptTracks).Id);
    }

    [Fact(DisplayName = "forced_pairing_below_the_score_threshold_is_applied")]
    public void Plan_ForcedPairingWithoutScore_IsApplied()
    {
        // Arrange
        RipFile rip = Rip("09 - Zzz.mp3", "Totally different", 9, 300);
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100));

        // Act
        ReplaceAlbumPlan automatic = PlanWith([rip], album, Options());
        ReplaceAlbumPlan forced = PlanWith([rip], album, Options(forced: new() { [1] = rip.Path }));

        // Assert
        Assert.Empty(automatic.Replacements);
        Assert.Equal(rip, Assert.Single(forced.Replacements).Rip);
        Assert.Empty(forced.Additions);
    }

    [Fact(DisplayName = "keeping_the_current_track_drops_its_candidates_without_adding_them")]
    public void Plan_KeepCurrentTrack_ExcludesCandidates()
    {
        // Arrange
        RipFile rip = Rip("01 - Alpha.mp3", "Alpha", 1, 100);
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100));

        // Act
        ReplaceAlbumPlan plan = PlanWith([rip], album, Options(forced: new() { [1] = null }));

        // Assert
        Assert.Equal(1, Assert.Single(plan.KeptTracks).Id);
        Assert.Equal(rip, Assert.Single(plan.ExcludedRips));
        Assert.Empty(plan.Replacements);
        Assert.Empty(plan.Additions);
    }

    [Fact(DisplayName = "ambiguous_pairing_is_reviewed_and_never_added")]
    public void Plan_AmbiguousPairing_IsReviewed()
    {
        // Arrange
        RipFile first = Rip("01 - Song.mp3", "Song", 1, 100);
        RipFile second = Rip("02 - Song.mp3", "Song", 1, 100);
        LibraryAlbum album = Album(Track(1, "01 - song.mp3", "Song", 1, 100));

        // Act
        ReplaceAlbumPlan plan = PlanWith([first, second], album, Options());

        // Assert
        PairingReview review = Assert.Single(plan.Reviews);
        Assert.Equal(EReviewReason.Ambiguous, review.Reason);
        Assert.Equal(2, review.Candidates.Count);
        Assert.Empty(plan.Additions);
        Assert.Empty(plan.Replacements);
    }

    [Theory(DisplayName = "duration_gap_above_four_seconds_is_reviewed")]
    [InlineData(105, true)]
    [InlineData(104, false)]
    public void Plan_DurationGap_ReviewedAboveThreshold(int ripDuration, bool reviewed)
    {
        // Arrange
        RipFile[] rips = [Rip("01 - Alpha.mp3", "Alpha", 1, ripDuration)];
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100));

        // Act
        ReplaceAlbumPlan plan = PlanWith(rips, album, Options());

        // Assert
        Assert.Single(plan.Replacements);
        Assert.Equal(reviewed, plan.Reviews.Any(r => r.Reason == EReviewReason.DurationGap && r.Current is not null));
    }

    [Fact(DisplayName = "lower_quality_rip_is_reviewed_then_applied_once_forced")]
    public void Plan_LowerQuality_ReviewedThenForced()
    {
        // Arrange
        RipFile rip = Rip("06 - Love Denied.mp3", "Love Denied", 6, 112, bitrate: 255_000);
        LibraryAlbum album = Album(Track(1, "love denied.mp3", "Love denied", 0, 112, bitrate: 256_000));

        // Act
        ReplaceAlbumPlan skipped = PlanWith([rip], album, Options());
        ReplaceAlbumPlan forced = PlanWith([rip], album, Options(forced: new() { [1] = rip.Path }));

        // Assert
        Assert.Equal(EReviewReason.LowerQuality, Assert.Single(skipped.Reviews).Reason);
        Assert.Empty(skipped.Replacements);
        Assert.Empty(skipped.Additions);
        Assert.True(Assert.Single(forced.Replacements).IsLowerQuality);
        Assert.Empty(forced.Reviews);
    }

    [Theory(DisplayName = "rip_folder_inside_the_library_blocks_the_album")]
    [InlineData(@"D:\Musique", true)]
    [InlineData(@"D:\Musique\other\rip", true)]
    [InlineData(LibraryFolder, true)]
    [InlineData(@"D:\MusiqueBackup\rip", false)]
    [InlineData(RipFolder, false)]
    public void Plan_RipFolderInsideLibrary_Blocks(string ripFolder, bool blocked)
    {
        // Arrange
        RipFile[] rips = [Rip("01 - Alpha.mp3", "Alpha", 1, 100)];
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100));

        // Act
        ReplaceAlbumPlan plan = PlanWith(rips, album, Options(roots: @"D:\Musique"), ripFolder);

        // Assert
        Assert.Equal(blocked, plan.Blockers.Any(b => b.Kind == EReplaceBlocker.RipInsideLibrary));
        Assert.Equal(!blocked, plan.CanApply);
    }

    [Fact(DisplayName = "pending_tag_writes_block_the_album")]
    public void Plan_PendingTagWrites_Blocks()
    {
        // Arrange
        RipFile[] rips = [Rip("01 - Alpha.mp3", "Alpha", 1, 100)];
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100)) with { HasPendingTagWrites = true };

        // Act
        ReplaceAlbumPlan plan = PlanWith(rips, album, Options());

        // Assert
        Assert.False(plan.CanApply);
        Assert.Contains(plan.Blockers, b => b.Kind == EReplaceBlocker.PendingTagWrites);
    }

    [Fact(DisplayName = "plan_key_is_stable_and_changes_with_a_pairing")]
    public void PlanKey_StableThenChangedByPairing()
    {
        // Arrange
        RipFile alpha = Rip("01 - Alpha.mp3", "Alpha", 1, 100);
        RipFile beta = Rip("02 - Beta.mp3", "Beta", 2, 200);
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100), Track(2, "02 - beta.mp3", "Beta", 2, 200));

        // Act
        string first = ReplaceAlbumPlanner.PlanKey(PlanWith([alpha, beta], album, Options()));
        string second = ReplaceAlbumPlanner.PlanKey(PlanWith([alpha, beta], album, Options()));
        string forced = ReplaceAlbumPlanner.PlanKey(PlanWith([alpha, beta], album, Options(forced: new() { [1] = beta.Path })));

        // Assert
        Assert.Equal(first, second);
        Assert.NotEqual(first, forced);
    }

    [Fact(DisplayName = "plan_key_changes_with_the_final_album_name")]
    public void PlanKey_ChangedByFinalAlbumName()
    {
        // Arrange
        RipFile alpha = Rip("01 - Alpha.mp3", "Alpha", 1, 100);
        LibraryAlbum album = Album(Track(1, "01 - alpha.mp3", "Alpha", 1, 100));
        ReplaceAlbumPlan plan = PlanWith([alpha], album, Options());

        // Act
        string ripName = ReplaceAlbumPlanner.PlanKey(plan);
        string sameName = ReplaceAlbumPlanner.PlanKey(plan.WithAlbumName(plan.NewAlbumName));
        string chosen = ReplaceAlbumPlanner.PlanKey(plan.WithAlbumName("Another Name"));

        // Assert
        Assert.Equal(ripName, sameName);
        Assert.NotEqual(ripName, chosen);
    }
}