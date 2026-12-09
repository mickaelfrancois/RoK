using System.Globalization;
using Rok.Application.Features.ListeningEvents;
using Rok.ViewModels.Common;

namespace Rok.PresentationTests.ViewModels.Common;

public class ListeningStatsViewModelTests
{
    private static ListeningStatsDto BuildStats(int listenCount = 5, long durationSeconds = 3600)
    {
        return new ListeningStatsDto
        {
            CompletedListenCount = listenCount,
            TotalDurationPlayedSeconds = durationSeconds,
            FirstListenedAt = new DateTime(2023, 3, 10, 12, 0, 0, DateTimeKind.Utc),
            LastListenedAt = new DateTime(2026, 4, 5, 21, 0, 0, DateTimeKind.Utc),
            PeakHour = 18,
            MonthlyListens =
            [
                new MonthlyListenCountDto { Year = 2026, Month = 3, Count = 2 },
                new MonthlyListenCountDto { Year = 2026, Month = 4, Count = 4 }
            ]
        };
    }

    [Fact(DisplayName = "SetStats should expose formatted values when the album was listened")]
    public void SetStats_ShouldExposeFormattedValues_WhenListened()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetStats(BuildStats(listenCount: 47, durationSeconds: 7320));

        // Assert
        Assert.True(sut.ShowStats);
        Assert.False(sut.ShowNeverListened);
        Assert.Equal("47", sut.ListenCountValue);
        Assert.Equal("2 h 02 min", sut.DurationValue);
        Assert.Contains("2023", sut.SinceValue);
        Assert.Equal("18h - 21h", sut.PeakHourValue);
    }

    [Fact(DisplayName = "SetStats should show never listened state when there is no completed listen")]
    public void SetStats_ShouldShowNeverListened_WhenNoCompletedListen()
    {
        // Arrange
        ListeningStatsViewModel sut = new();
        ListeningStatsDto stats = new();

        // Act
        sut.SetStats(stats);

        // Assert
        Assert.False(sut.ShowStats);
        Assert.True(sut.ShowNeverListened);
    }

    [Fact(DisplayName = "SetStats should format durations under one hour in minutes")]
    public void SetStats_ShouldFormatShortDurations_InMinutes()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetStats(BuildStats(durationSeconds: 2700));

        // Assert
        Assert.Equal("45 min", sut.DurationValue);
    }

    [Fact(DisplayName = "SetStats should scale monthly bars relative to the most active month")]
    public void SetStats_ShouldScaleMonthlyBars_RelativeToMostActiveMonth()
    {
        // Arrange
        ListeningStatsViewModel sut = new();
        ListeningStatsDto stats = BuildStats();
        stats.MonthlyListens =
        [
            new MonthlyListenCountDto { Year = 2026, Month = 2, Count = 0 },
            new MonthlyListenCountDto { Year = 2026, Month = 3, Count = 2 },
            new MonthlyListenCountDto { Year = 2026, Month = 4, Count = 4 }
        ];

        // Act
        sut.SetStats(stats);

        // Assert
        Assert.Equal(3, sut.MonthlyBars.Count);
        Assert.Equal(2, sut.MonthlyBars[0].Height);
        Assert.Equal(20, sut.MonthlyBars[1].Height);
        Assert.Equal(40, sut.MonthlyBars[2].Height);
    }

    [Fact(DisplayName = "SetStats should include the listen count in each bar tooltip")]
    public void SetStats_ShouldIncludeListenCount_InBarTooltips()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetStats(BuildStats());

        // Assert
        Assert.EndsWith(": 4", sut.MonthlyBars[1].Tooltip);
        Assert.Contains("2026", sut.MonthlyBars[1].Tooltip);
    }

    [Fact(DisplayName = "SetProgression should expose counts and label")]
    public void SetProgression_ShouldExposeCountsAndLabel()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetProgression(12, 14);

        // Assert
        Assert.True(sut.ShowProgression);
        Assert.Equal(12, sut.ListenedItemCount);
        Assert.Equal(14, sut.TotalItemCount);
        Assert.Equal("12/14", sut.ProgressionLabel);
    }

    [Fact(DisplayName = "SetProgression should stay hidden when the album has no track")]
    public void SetProgression_ShouldStayHidden_WhenNoTrack()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetProgression(0, 0);

        // Assert
        Assert.False(sut.ShowProgression);
    }

    [Fact(DisplayName = "full_album_play_count_is_zero_for_an_album_without_track")]
    public void ComputeFullAlbumPlayCount_ShouldReturnZero_WhenNoTrack()
    {
        // Arrange
        Dictionary<long, int> completed = new() { [1] = 3 };

        // Act
        int count = ListeningStatsViewModel.ComputeFullAlbumPlayCount([], completed);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact(DisplayName = "full_album_play_count_is_zero_when_one_track_was_never_played")]
    public void ComputeFullAlbumPlayCount_ShouldReturnZero_WhenOneTrackNeverPlayed()
    {
        // Arrange
        Dictionary<long, int> completed = new() { [1] = 4 };

        // Act
        int count = ListeningStatsViewModel.ComputeFullAlbumPlayCount([(1, 2), (2, 0)], completed);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact(DisplayName = "full_album_play_count_takes_for_each_track_the_highest_of_legacy_counter_and_completed_events")]
    public void ComputeFullAlbumPlayCount_ShouldTakeMinimumOfPerTrackMaximum()
    {
        // Arrange
        Dictionary<long, int> completed = new() { [1] = 2, [3] = 1 };

        // Act
        int count = ListeningStatsViewModel.ComputeFullAlbumPlayCount([(1, 0), (2, 1), (3, 5)], completed);

        // Assert
        Assert.Equal(1, count);
    }

    [Fact(DisplayName = "full_album_play_count_is_at_least_one_when_every_track_was_listened")]
    public void ComputeFullAlbumPlayCount_ShouldBeAtLeastOne_WhenEveryTrackListened()
    {
        // Arrange
        Dictionary<long, int> completed = new() { [1] = 3, [2] = 2 };

        // Act
        int count = ListeningStatsViewModel.ComputeFullAlbumPlayCount([(1, 0), (2, 0)], completed);

        // Assert
        Assert.Equal(2, count);
    }

    [Theory(DisplayName = "french_uses_the_singular_for_zero_and_one")]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void IsSingular_ShouldUseSingularForZeroAndOne_InFrench(int count, bool expected)
    {
        // Arrange
        CultureInfo culture = CultureInfo.GetCultureInfo("fr-FR");

        // Act
        bool isSingular = ListeningStatsViewModel.IsSingular(count, culture);

        // Assert
        Assert.Equal(expected, isSingular);
    }

    [Theory(DisplayName = "english_and_spanish_use_the_singular_for_one_only")]
    [InlineData("en-US", 0, false)]
    [InlineData("en-US", 1, true)]
    [InlineData("en-US", 2, false)]
    [InlineData("es-ES", 0, false)]
    [InlineData("es-ES", 1, true)]
    [InlineData("es-ES", 2, false)]
    public void IsSingular_ShouldUseSingularForOneOnly_InOtherLanguages(string cultureName, int count, bool expected)
    {
        // Arrange
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);

        // Act
        bool isSingular = ListeningStatsViewModel.IsSingular(count, culture);

        // Assert
        Assert.Equal(expected, isSingular);
    }

    [Fact(DisplayName = "set_listen_count_replaces_the_displayed_count")]
    public void SetListenCount_ShouldReplaceDisplayedCount()
    {
        // Arrange
        ListeningStatsViewModel sut = new();
        sut.SetStats(BuildStats(listenCount: 47));

        // Act
        sut.SetListenCount(0);

        // Assert
        Assert.Equal("0", sut.ListenCountValue);
        Assert.True(sut.ShowStats);
    }

    [Fact(DisplayName = "never_listened_is_shown_only_when_there_is_no_completed_event_and_no_listened_item")]
    public void ShowNeverListened_ShouldBeTrue_WhenBothSourcesAreEmpty()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetStats(new ListeningStatsDto());
        sut.SetProgression(0, 12);

        // Assert
        Assert.True(sut.ShowNeverListened);
        Assert.False(sut.ShowStats);
        Assert.True(sut.ShowProgression);
    }

    [Fact(DisplayName = "an_item_listened_through_the_legacy_counter_only_hides_never_listened")]
    public void ShowNeverListened_ShouldBeFalse_WhenOnlyLegacyListensExist()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetStats(new ListeningStatsDto());
        sut.SetProgression(3, 12);

        // Assert
        Assert.False(sut.ShowNeverListened);
        Assert.True(sut.ShowStats);
    }

    [Fact(DisplayName = "a_completed_event_hides_never_listened_even_without_listened_item")]
    public void ShowNeverListened_ShouldBeFalse_WhenCompletedEventsExist()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetStats(BuildStats(listenCount: 2));
        sut.SetProgression(0, 0);

        // Assert
        Assert.False(sut.ShowNeverListened);
        Assert.True(sut.ShowStats);
    }

    [Fact(DisplayName = "nothing_is_shown_while_the_stats_are_not_loaded")]
    public void ShowNeverListened_ShouldBeFalse_WhenStatsNotLoaded()
    {
        // Arrange
        ListeningStatsViewModel sut = new();

        // Act
        sut.SetProgression(0, 12);

        // Assert
        Assert.False(sut.ShowNeverListened);
        Assert.False(sut.ShowStats);
    }
}