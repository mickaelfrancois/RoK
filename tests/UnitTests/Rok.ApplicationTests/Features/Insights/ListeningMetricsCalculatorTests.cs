using Rok.Application.Features.Insights;

namespace Rok.ApplicationTests.Features.Insights;

public class ListeningMetricsCalculatorTests
{
    private static readonly DateTime Start = new(2026, 4, 5, 14, 0, 0);

    private static ListeningEventSample Sample(long trackId, int minutes, bool skipped = false)
        => new(trackId, 1, 1, 1, Start.AddMinutes(minutes), skipped, 180, "Rock");

    [Fact(DisplayName = "ComputeProfile_with_default_period_equals_one_month")]
    public void ComputeProfile_DefaultPeriod_EqualsOneMonth()
    {
        // Arrange
        ListeningMetrics metrics = new(10, 20, 30, 5, 15);

        // Act
        ListeningProfile byDefault = ListeningMetricsCalculator.ComputeProfile(metrics);
        ListeningProfile explicitOneMonth = ListeningMetricsCalculator.ComputeProfile(metrics, 1);

        // Assert
        Assert.Equal(explicitOneMonth, byDefault);
    }

    [Fact(DisplayName = "ComputeProfile_over_one_month_saturates_diversity_and_long_sessions")]
    public void ComputeProfile_OneMonth_SaturatesDiversityAndLongSessions()
    {
        // Arrange
        ListeningMetrics metrics = new(0, 0, 60, 25, 12);

        // Act
        ListeningProfile profile = ListeningMetricsCalculator.ComputeProfile(metrics, 1);

        // Assert
        Assert.Equal(ListeningProfile.CuriousExplorer, profile);
    }

    [Fact(DisplayName = "ComputeProfile_over_twelve_months_does_not_saturate_and_differs_from_one_month")]
    public void ComputeProfile_TwelveMonths_DiffersFromOneMonth()
    {
        // Arrange
        ListeningMetrics metrics = new(0, 0, 60, 25, 12);

        // Act
        ListeningProfile profile = ListeningMetricsCalculator.ComputeProfile(metrics, 12);

        // Assert
        Assert.Equal(ListeningProfile.FocusMode, profile);
    }

    [Fact(DisplayName = "ComputeProfile_with_a_late_peak_hour_and_no_other_signal_is_night_owl")]
    public void ComputeProfile_LatePeakHour_IsNightOwl()
    {
        // Arrange
        ListeningMetrics metrics = new(10, 0, 0, 0, 23);

        // Act
        ListeningProfile profile = ListeningMetricsCalculator.ComputeProfile(metrics);

        // Assert
        Assert.Equal(ListeningProfile.NightOwl, profile);
    }

    [Fact(DisplayName = "DetectSessions_splits_when_gap_exceeds_thirty_minutes")]
    public void DetectSessions_GapOverThirtyMinutes_StartsNewSession()
    {
        // Arrange
        List<ListeningEventSample> events = [Sample(1, 0), Sample(2, 30), Sample(3, 61)];

        // Act
        List<ListeningSession> sessions = ListeningMetricsCalculator.DetectSessions(events);

        // Assert
        Assert.Equal(2, sessions.Count);
        Assert.Equal(2, sessions[0].TrackCount);
        Assert.Equal(1, sessions[1].TrackCount);
    }

    [Fact(DisplayName = "DetectSessions_flags_a_session_of_five_events_as_long")]
    public void DetectSessions_FiveEvents_IsLong()
    {
        // Arrange
        List<ListeningEventSample> events = [Sample(1, 0), Sample(1, 5), Sample(1, 10), Sample(1, 15), Sample(1, 20)];

        // Act
        List<ListeningSession> sessions = ListeningMetricsCalculator.DetectSessions(events);

        // Assert
        Assert.True(Assert.Single(sessions).IsLong);
    }

    [Fact(DisplayName = "Rates_and_peak_hour_are_neutral_on_empty_input")]
    public void Metrics_EmptyInput_AreNeutral()
    {
        // Arrange
        List<ListeningEventSample> events = [];

        // Act
        double skip = ListeningMetricsCalculator.SkipRate(events);
        double replay = ListeningMetricsCalculator.ReplayRate(events);
        double fidelity = ListeningMetricsCalculator.FidelityRate(events);
        int peak = ListeningMetricsCalculator.GlobalPeakHour(events);

        // Assert
        Assert.Equal(0d, skip);
        Assert.Equal(0d, replay);
        Assert.Equal(0d, fidelity);
        Assert.Equal(-1, peak);
    }

    [Fact(DisplayName = "ReplayRate_counts_a_track_replayed_within_two_hours")]
    public void ReplayRate_SameTrackWithinTwoHours_IsCounted()
    {
        // Arrange
        List<ListeningEventSample> events = [Sample(1, 0), Sample(2, 10), Sample(1, 20)];

        // Act
        double replay = ListeningMetricsCalculator.ReplayRate(events);

        // Assert
        Assert.Equal(100d / 3, replay, 6);
    }

    [Fact(DisplayName = "ComputeBadges_returns_neutral_badges_for_a_calm_listener")]
    public void ComputeBadges_CalmListener_ReturnsExpectedBadges()
    {
        // Arrange
        ListeningMetrics metrics = new(0, 0, 2, 0, 8);

        // Act
        List<BadgeDto> badges = ListeningMetricsCalculator.ComputeBadges(metrics, 0);

        // Assert
        Assert.Equal(
            [Badge.SmoothListener, Badge.FreshSeeker, Badge.UltraFocus, Badge.ShortSessions, Badge.EarlyBird, Badge.Eclectic],
            badges.Select(b => b.Id).ToArray());
    }
}