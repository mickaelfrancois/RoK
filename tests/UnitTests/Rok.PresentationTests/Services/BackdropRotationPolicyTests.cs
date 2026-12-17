using Rok.Services;

namespace Rok.PresentationTests.Services;

public class BackdropRotationPolicyTests
{
    private static readonly TimeSpan Long = TimeSpan.FromMinutes(3);

    [Theory(DisplayName = "rotation_needs_at_least_two_backdrops")]
    [InlineData(0)]
    [InlineData(1)]
    public void ShouldRotate_WithLessThanTwoBackdrops_ReturnsFalse(int count)
    {
        // Arrange
        // Act
        bool result = BackdropRotationPolicy.ShouldRotate(count, Long, Long);

        // Assert
        Assert.False(result);
    }

    [Theory(DisplayName = "rotation_stops_when_the_track_is_about_to_end")]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(45)]
    public void ShouldRotate_WhenRemainingIsShort_ReturnsFalse(int remainingSeconds)
    {
        // Arrange
        TimeSpan remaining = TimeSpan.FromSeconds(remainingSeconds);

        // Act
        bool result = BackdropRotationPolicy.ShouldRotate(3, remaining, Long);

        // Assert
        Assert.False(result);
    }

    [Theory(DisplayName = "rotation_waits_for_the_interval_since_the_last_change")]
    [InlineData(0)]
    [InlineData(44)]
    public void ShouldRotate_BeforeTheInterval_ReturnsFalse(int sinceSeconds)
    {
        // Arrange
        TimeSpan since = TimeSpan.FromSeconds(sinceSeconds);

        // Act
        bool result = BackdropRotationPolicy.ShouldRotate(3, Long, since);

        // Assert
        Assert.False(result);
    }

    [Theory(DisplayName = "rotation_happens_after_the_interval_with_enough_time_left")]
    [InlineData(2, 46, 45)]
    [InlineData(11, 180, 60)]
    public void ShouldRotate_WhenAllRulesPass_ReturnsTrue(int count, int remainingSeconds, int sinceSeconds)
    {
        // Arrange
        TimeSpan remaining = TimeSpan.FromSeconds(remainingSeconds);
        TimeSpan since = TimeSpan.FromSeconds(sinceSeconds);

        // Act
        bool result = BackdropRotationPolicy.ShouldRotate(count, remaining, since);

        // Assert
        Assert.True(result);
    }

    [Fact(DisplayName = "next_index_never_repeats_the_current_backdrop")]
    public void PickNextIndex_NeverReturnsTheCurrentIndex()
    {
        // Arrange
        const int count = 4;

        for (int current = 0; current < count; current++)
        {
            HashSet<int> picked = [];

            // Act
            for (int roll = 0; roll < count - 1; roll++)
                picked.Add(BackdropRotationPolicy.PickNextIndex(count, current, roll));

            // Assert
            Assert.DoesNotContain(current, picked);
            Assert.Equal(count - 1, picked.Count);
        }
    }

    [Fact(DisplayName = "next_index_uses_the_roll_when_nothing_is_shown")]
    public void PickNextIndex_WithoutCurrent_ReturnsRoll()
    {
        // Arrange
        // Act
        int result = BackdropRotationPolicy.PickNextIndex(3, -1, 2);

        // Assert
        Assert.Equal(2, result);
    }
}