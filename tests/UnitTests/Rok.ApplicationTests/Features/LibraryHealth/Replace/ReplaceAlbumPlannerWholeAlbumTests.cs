using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.ApplicationTests.Features.LibraryHealth.Replace;

public class ReplaceAlbumPlannerWholeAlbumTests
{
    private const string LibraryFolder = @"D:\Musique\band\album";
    private const string RipFolder = @"C:\Rips\Band\Album";

    private static RipFile Rip(string fileName, string title, int? number, int duration, int bitrate = 270_000) =>
        new(Path.Combine(RipFolder, fileName), title, number, duration, bitrate, "Band", "Album");

    private static LibraryTrack Track(long id, string fileName, string title, int? number, long duration, long bitrate = 128_000) =>
        new(id, title, number, duration, bitrate, Path.Combine(LibraryFolder, fileName), "band", "Metal");

    private static LibraryAlbum Album(params LibraryTrack[] tracks) => new(1, "album", "band", "Metal", false, tracks);

    private static ReplaceAlbumPlan Plan(IReadOnlyList<RipFile> rips, LibraryAlbum album, bool whole, IReadOnlyDictionary<long, string?>? forced = null, Func<string, bool>? exists = null) =>
        ReplaceAlbumPlanner.Plan(RipFolder, rips, album, exists ?? (_ => false), new ReplacePlanOptions(false, forced ?? new Dictionary<long, string?>(), []) { ReplaceWholeAlbum = whole });

    [Fact(DisplayName = "whole_album_pairs_on_the_title_whatever_the_duration_and_the_number")]
    public void Plan_WholeAlbum_PairsOnTitleAlone()
    {
        // Arrange
        LibraryTrack track = Track(1, "02 - masters of puppets.mp3", "Masters of puppets", 2, 572);
        RipFile rip = Rip("03 - Master Of Puppets (Live) [Explicit].mp3", "Master Of Puppets (Live) [Explicit]", 3, 520);

        // Act
        ReplaceAlbumPlan paired = Plan([rip], Album(track), whole: false);
        ReplaceAlbumPlan whole = Plan([rip], Album(track), whole: true);

        // Assert
        Assert.Empty(paired.Replacements);
        Assert.Equal(1L, Assert.Single(whole.Replacements).Track.Id);
        Assert.Empty(whole.Additions);
        Assert.Empty(whole.RemovedTracks);
        Assert.Empty(whole.KeptTracks);
    }

    [Fact(DisplayName = "whole_album_prefers_the_track_with_the_same_duration_when_two_titles_are_close")]
    public void Plan_WholeAlbum_BreaksCloseTitlesByDuration()
    {
        // Arrange
        LibraryTrack typo = Track(1, "01 - nothig else matters.mp3", "Nothig else matters", 1, 406);
        LibraryTrack mislabelled = Track(11, "11 - nothing else matters.mp3", "Nothing else matters", 11, 540);
        RipFile rip = Rip("12 - Nothing Else Matters (Live).mp3", "Nothing Else Matters (Live)", 12, 407);

        // Act
        ReplaceAlbumPlan plan = Plan([rip], Album(typo, mislabelled), whole: true);

        // Assert
        Assert.Equal(1L, Assert.Single(plan.Replacements).Track.Id);
        Assert.Equal(11L, Assert.Single(plan.RemovedTracks).Id);
        Assert.Empty(plan.Reviews);
    }

    [Fact(DisplayName = "whole_album_keeps_the_exact_title_when_the_other_title_is_far_whatever_the_duration")]
    public void Plan_WholeAlbum_DurationDoesNotBeatAFarTitle()
    {
        // Arrange
        LibraryTrack exact = Track(1, "01 - fuel.mp3", "Fuel", 1, 300);
        LibraryTrack other = Track(2, "02 - fuels.mp3", "Fuels", 2, 275);
        RipFile rip = Rip("06 - Fuel (Live).mp3", "Fuel (Live)", 6, 276);

        // Act
        ReplaceAlbumPlan plan = Plan([rip], Album(exact, other), whole: true);

        // Assert
        Assert.Equal(1L, Assert.Single(plan.Replacements).Track.Id);
    }

    [Fact(DisplayName = "whole_album_does_not_pair_a_different_title_at_the_same_position_and_duration")]
    public void Plan_WholeAlbum_RefusesADifferentTitle()
    {
        // Arrange
        LibraryTrack track = Track(1, "01 - the call of ktullu.mp3", "The call of ktullu", 1, 150);
        RipFile ecstasy = Rip("01 - The Ecstasy Of Gold (Live).mp3", "The Ecstasy Of Gold (Live)", 1, 150);
        RipFile ktulu = Rip("02 - The Call Of Ktulu (Live).mp3", "The Call Of Ktulu (Live)", 2, 580);

        // Act
        ReplaceAlbumPlan paired = Plan([ecstasy], Album(track), whole: false);
        ReplaceAlbumPlan whole = Plan([ecstasy, ktulu], Album(track), whole: true);

        // Assert
        Assert.Same(ecstasy, Assert.Single(paired.Replacements).Rip);
        Assert.Same(ktulu, Assert.Single(whole.Replacements).Rip);
        Assert.Same(ecstasy, Assert.Single(whole.Additions).Rip);
    }

    [Fact(DisplayName = "whole_album_removes_the_tracks_without_a_ripped_file_and_adds_every_other_rip")]
    public void Plan_WholeAlbum_RemovesUnpairedTracks()
    {
        // Arrange
        LibraryTrack typo = Track(1, "01 - nothig else matters.mp3", "Nothig else matters", 1, 406);
        LibraryTrack right = Track(2, "11 - nothing else matters.mp3", "Nothing else matters", 11, 540);
        RipFile rip = Rip("12 - Nothing Else Matters (Live).mp3", "Nothing Else Matters (Live)", 12, 390);
        RipFile bonus = Rip("13 - Bonus.mp3", "Bonus", 13, 200);

        // Act
        ReplaceAlbumPlan plan = Plan([rip, bonus], Album(typo, right), whole: true);

        // Assert
        Assert.Equal(2L, Assert.Single(plan.Replacements).Track.Id);
        Assert.Same(bonus, Assert.Single(plan.Additions).Rip);
        Assert.Equal(1L, Assert.Single(plan.RemovedTracks).Id);
        Assert.Empty(plan.KeptTracks);
        Assert.True(plan.ReplacesWholeAlbum);
        Assert.True(plan.CanApply);
    }

    [Fact(DisplayName = "whole_album_replaces_a_track_by_a_file_with_a_lower_bitrate")]
    public void Plan_WholeAlbum_IgnoresLowerQuality()
    {
        // Arrange
        LibraryTrack track = Track(1, "01 - song.flac", "Song", 1, 200, bitrate: 900_000);
        RipFile rip = Rip("01 - Song.mp3", "Song", 1, 200, bitrate: 256_000);

        // Act
        ReplaceAlbumPlan plan = Plan([rip], Album(track), whole: true);

        // Assert
        Assert.Single(plan.Replacements);
        Assert.Empty(plan.SkippedLowerQuality);
        Assert.Empty(plan.Reviews);
    }

    [Fact(DisplayName = "whole_album_forced_keep_removes_the_track_and_adds_its_candidate")]
    public void Plan_WholeAlbum_ForcedNull_RemovesTheTrackAndAddsTheRip()
    {
        // Arrange
        LibraryTrack track = Track(1, "01 - song.mp3", "Song", 1, 200);
        RipFile rip = Rip("01 - Song.mp3", "Song", 1, 200);
        Dictionary<long, string?> forced = new() { [1] = null };

        // Act
        ReplaceAlbumPlan paired = Plan([rip], Album(track), whole: false, forced);
        ReplaceAlbumPlan whole = Plan([rip], Album(track), whole: true, forced);

        // Assert
        Assert.Same(rip, Assert.Single(paired.ExcludedRips));
        Assert.Empty(whole.ExcludedRips);
        Assert.Same(rip, Assert.Single(whole.Additions).Rip);
        Assert.Equal(1L, Assert.Single(whole.RemovedTracks).Id);
    }

    [Fact(DisplayName = "whole_album_lets_a_new_file_take_the_name_of_a_removed_track")]
    public void Plan_WholeAlbum_RemovedTrackFreesItsName()
    {
        // Arrange
        LibraryTrack track = Track(1, "01 - Intro.mp3", "Old intro", 1, 100);
        RipFile rip = Rip("01 - Intro.mp3", "Totally new", 1, 300);
        string taken = Path.Combine(LibraryFolder, "01 - Intro.mp3");

        // Act
        ReplaceAlbumPlan paired = Plan([rip], Album(track), whole: false, exists: path => path == taken);
        ReplaceAlbumPlan whole = Plan([rip], Album(track), whole: true, exists: path => path == taken);

        // Assert
        Assert.Contains(paired.Blockers, b => b.Kind == EReplaceBlocker.DestinationOccupied);
        Assert.DoesNotContain(whole.Blockers, b => b.Kind == EReplaceBlocker.DestinationOccupied);
        Assert.Equal(1L, Assert.Single(whole.RemovedTracks).Id);
    }

    [Fact(DisplayName = "plan_key_tells_the_whole_album_mode_apart_even_with_the_same_pairings")]
    public void PlanKey_DiffersBetweenModes()
    {
        // Arrange
        LibraryTrack track = Track(1, "01 - song.mp3", "Song", 1, 200);
        RipFile rip = Rip("01 - Song.mp3", "Song", 1, 200);

        // Act
        string paired = ReplaceAlbumPlanner.PlanKey(Plan([rip], Album(track), whole: false));
        string whole = ReplaceAlbumPlanner.PlanKey(Plan([rip], Album(track), whole: true));

        // Assert
        Assert.NotEqual(paired, whole);
    }

    [Fact(DisplayName = "plan_key_lists_the_removed_tracks")]
    public void PlanKey_ListsRemovedTracks()
    {
        // Arrange
        LibraryTrack kept = Track(1, "01 - song.mp3", "Song", 1, 200);
        LibraryTrack extra = Track(2, "02 - extra.mp3", "Extra", 2, 200);
        RipFile rip = Rip("01 - Song.mp3", "Song", 1, 200);
        ReplaceAlbumPlan plan = Plan([rip], Album(kept, extra), whole: true);

        // Act
        string key = ReplaceAlbumPlanner.PlanKey(plan);

        // Assert
        Assert.Contains("D:2", key.Split('\n'));
    }

    [Theory(DisplayName = "whole_album_is_suggested_when_the_counts_differ_or_tracks_and_rips_stay_unpaired")]
    [InlineData(new[] { "Song", "Other" }, new[] { "Song", "Other" }, false)]
    [InlineData(new[] { "Song", "Other" }, new[] { "Song" }, true)]
    [InlineData(new[] { "Song", "Other" }, new[] { "Song", "Different" }, true)]
    public void SuggestsWholeReplacement_FollowsTheRule(string[] trackTitles, string[] ripTitles, bool expected)
    {
        // Arrange
        LibraryTrack[] tracks = [.. trackTitles.Select((title, i) => Track(i + 1, $"{i + 1:00} - {title}.mp3", title, i + 1, 200 + (i * 50)))];
        RipFile[] rips = [.. ripTitles.Select((title, i) => Rip($"{i + 1:00} - {title}.mp3", title, i + 1, 200 + (i * 50) + (title == "Different" ? 100 : 0)))];
        ReplaceAlbumPlan plan = Plan(rips, Album(tracks), whole: false);

        // Act
        bool suggested = ReplaceAlbumPlanner.SuggestsWholeReplacement(plan, rips.Length);

        // Assert
        Assert.Equal(expected, suggested);
    }
}