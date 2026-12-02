using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public class SmartPlaylistRelativeDurationTests
{
    [Theory(DisplayName = "relative_duration_picks_largest_exact_unit")]
    [InlineData(7, 1, SmartPlaylistDurationUnit.Weeks)]
    [InlineData(14, 2, SmartPlaylistDurationUnit.Weeks)]
    [InlineData(30, 1, SmartPlaylistDurationUnit.Months)]
    [InlineData(180, 6, SmartPlaylistDurationUnit.Months)]
    [InlineData(365, 1, SmartPlaylistDurationUnit.Years)]
    [InlineData(730, 2, SmartPlaylistDurationUnit.Years)]
    [InlineData(45, 45, SmartPlaylistDurationUnit.Days)]
    public void FromDays_PicksLargestExactUnit(int days, int amount, SmartPlaylistDurationUnit unit)
    {
        // Act
        SmartPlaylistRelativeDuration duration = SmartPlaylistRelativeDuration.FromDays(days);

        // Assert
        Assert.Equal(amount, duration.Amount);
        Assert.Equal(unit, duration.Unit);
        Assert.Equal(days, duration.ToDays());
    }

    [Theory(DisplayName = "common_unit_is_the_largest_dividing_every_bound")]
    [InlineData(30, 90, null, SmartPlaylistDurationUnit.Months)]
    [InlineData(7, 30, null, SmartPlaylistDurationUnit.Days)]
    [InlineData(0, 365, null, SmartPlaylistDurationUnit.Years)]
    [InlineData(0, 0, SmartPlaylistDurationUnit.Weeks, SmartPlaylistDurationUnit.Days)]
    [InlineData(30, 90, SmartPlaylistDurationUnit.Days, SmartPlaylistDurationUnit.Days)]
    [InlineData(14, 30, SmartPlaylistDurationUnit.Weeks, SmartPlaylistDurationUnit.Days)]
    [InlineData(-7, 14, null, SmartPlaylistDurationUnit.Days)]
    public void CommonUnit_IsLargestDividingEveryBound(int first, int second, SmartPlaylistDurationUnit? chosen, SmartPlaylistDurationUnit expected)
    {
        // Act
        SmartPlaylistDurationUnit unit = SmartPlaylistRelativeDuration.CommonUnit([first, second], chosen);

        // Assert
        Assert.Equal(expected, unit);
    }

    [Fact(DisplayName = "common_unit_without_bound_keeps_the_chosen_unit")]
    public void CommonUnit_WithoutBound_KeepsChosenUnit()
    {
        // Act
        SmartPlaylistDurationUnit unit = SmartPlaylistRelativeDuration.CommonUnit([], SmartPlaylistDurationUnit.Years);

        // Assert
        Assert.Equal(SmartPlaylistDurationUnit.Years, unit);
    }

    [Theory(DisplayName = "relative_duration_round_trips_through_the_stored_text")]
    [InlineData("90")]
    [InlineData("1")]
    [InlineData("0")]
    public void StoredValue_RoundTrips(string stored)
    {
        // Act
        bool parsed = SmartPlaylistRelativeDuration.TryFromStoredValue(stored, out SmartPlaylistRelativeDuration duration);

        // Assert
        Assert.True(parsed);
        Assert.Equal(stored, duration.ToStoredValue());
    }

    [Theory(DisplayName = "relative_duration_rejects_text_that_is_not_a_number")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("1.5")]
    public void TryFromStoredValue_RejectsInvalidText(string? stored)
    {
        // Act
        bool parsed = SmartPlaylistRelativeDuration.TryFromStoredValue(stored, out SmartPlaylistRelativeDuration duration);

        // Assert
        Assert.False(parsed);
        Assert.Equal(default, duration);
    }

    [Theory(DisplayName = "relative_duration_converts_chosen_unit_to_days")]
    [InlineData(3, SmartPlaylistDurationUnit.Days, 3)]
    [InlineData(2, SmartPlaylistDurationUnit.Weeks, 14)]
    [InlineData(6, SmartPlaylistDurationUnit.Months, 180)]
    [InlineData(1, SmartPlaylistDurationUnit.Years, 365)]
    public void ToDays_ConvertsUnits(int amount, SmartPlaylistDurationUnit unit, int days)
    {
        // Act
        int result = new SmartPlaylistRelativeDuration(amount, unit).ToDays();

        // Assert
        Assert.Equal(days, result);
    }

    [Theory(DisplayName = "relative_duration_saturates_instead_of_overflowing")]
    [InlineData(int.MaxValue, SmartPlaylistDurationUnit.Years)]
    [InlineData(int.MaxValue, SmartPlaylistDurationUnit.Months)]
    [InlineData(SmartPlaylistRelativeDuration.MaxDays + 1, SmartPlaylistDurationUnit.Days)]
    public void ToDays_WithHugeAmount_IsCappedToTheMaximum(int amount, SmartPlaylistDurationUnit unit)
    {
        // Arrange
        SmartPlaylistRelativeDuration duration = new(amount, unit);

        // Act
        int result = duration.ToDays();

        // Assert
        Assert.Equal(SmartPlaylistRelativeDuration.MaxDays, result);
        Assert.Equal("36500", duration.ToStoredValue());
    }
}