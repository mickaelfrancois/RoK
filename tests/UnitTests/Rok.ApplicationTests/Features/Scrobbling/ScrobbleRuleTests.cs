using Rok.Application.Features.Scrobbling;

namespace Rok.ApplicationTests.Features.Scrobbling;

public class ScrobbleRuleTests
{
    [Fact(DisplayName = "scrobble_rule_rejects_track_of_30_seconds")]
    public void IsEligible_TrackOf30Seconds_ReturnsFalse()
    {
        // Act
        bool result = ScrobbleRule.IsEligible(30, 30);

        // Assert
        Assert.False(result);
    }

    [Theory(DisplayName = "scrobble_rule_applies_half_duration_boundary")]
    [InlineData(31, 16, true)]
    [InlineData(31, 15, false)]
    public void IsEligible_HalfDurationBoundary(long total, long played, bool expected)
    {
        // Act
        bool result = ScrobbleRule.IsEligible(total, played);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "scrobble_rule_caps_requirement_at_four_minutes")]
    [InlineData(1200, 240, true)]
    [InlineData(1200, 239, false)]
    public void IsEligible_FourMinuteCap(long total, long played, bool expected)
    {
        // Act
        bool result = ScrobbleRule.IsEligible(total, played);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "scrobble_rule_rejects_unknown_duration")]
    [InlineData(0, 0)]
    [InlineData(0, 500)]
    public void IsEligible_ZeroDuration_ReturnsFalse(long total, long played)
    {
        // Act
        bool result = ScrobbleRule.IsEligible(total, played);

        // Assert
        Assert.False(result);
    }
}