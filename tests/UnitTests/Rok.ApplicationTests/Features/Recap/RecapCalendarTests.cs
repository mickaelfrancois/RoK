using Rok.Application.Features.Recap;

namespace Rok.ApplicationTests.Features.Recap;

public class RecapCalendarTests
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private static DateTimeOffset ParisTime(int year, int month, int day, int hour = 12)
        => new(new DateTime(year, month, day, hour, 0, 0), Paris.GetUtcOffset(new DateTime(year, month, day, hour, 0, 0)));

    [Theory(DisplayName = "highlight_window_is_the_preview_in_december_and_the_final_recap_in_january")]
    [InlineData(2026, 12, 2026, false)]
    [InlineData(2027, 1, 2026, true)]
    public void GetHighlightWindow_DecemberAndJanuary_GivesTheYearToHighlight(int nowYear, int nowMonth, int expectedYear, bool expectedFinal)
    {
        // Arrange
        DateTimeOffset now = ParisTime(nowYear, nowMonth, 15);

        // Act
        RecapHighlightWindow? window = RecapCalendar.GetHighlightWindow(now);

        // Assert
        Assert.Equal(new RecapHighlightWindow(expectedYear, expectedFinal), window);
    }

    [Theory(DisplayName = "highlight_window_is_absent_outside_december_and_january_and_before_the_first_recap_year")]
    [InlineData(2027, 2)]
    [InlineData(2027, 11)]
    [InlineData(2025, 12)]
    [InlineData(2026, 1)]
    public void GetHighlightWindow_OtherMonths_IsNull(int nowYear, int nowMonth)
    {
        // Arrange
        DateTimeOffset now = ParisTime(nowYear, nowMonth, 15);

        // Act
        RecapHighlightWindow? window = RecapCalendar.GetHighlightWindow(now);

        // Assert
        Assert.Null(window);
    }

    [Theory(DisplayName = "highlight_window_key_separates_the_preview_from_the_final_recap")]
    [InlineData(2026, false, "2026-preview")]
    [InlineData(2026, true, "2026-final")]
    public void HighlightWindowKey_SeparatesPreviewAndFinal(int year, bool isFinal, string expected)
    {
        // Act
        string key = new RecapHighlightWindow(year, isFinal).Key;

        // Assert
        Assert.Equal(expected, key);
    }

    [Fact(DisplayName = "preview_is_not_available_on_30_november_local")]
    public void IsPreviewAvailable_30November_False()
    {
        // Arrange
        DateTimeOffset now = ParisTime(2026, 11, 30, 23);

        // Act
        bool available = RecapCalendar.IsPreviewAvailable(now, Paris);

        // Assert
        Assert.False(available);
    }

    [Fact(DisplayName = "preview_is_available_on_1_december_local_even_when_it_is_still_november_in_utc")]
    public void IsPreviewAvailable_1DecemberLocal_True()
    {
        // Arrange
        DateTimeOffset now = new(2026, 11, 30, 23, 30, 0, TimeSpan.Zero);

        // Act
        bool available = RecapCalendar.IsPreviewAvailable(now, Paris);

        // Assert
        Assert.True(available);
    }

    [Fact(DisplayName = "preview_period_ends_at_the_start_of_today_excluded")]
    public void GetPeriod_PreviewOn1December_EndsAtTodayMidnight()
    {
        // Arrange
        DateTimeOffset now = ParisTime(2026, 12, 1, 10);

        // Act
        RecapPeriod? period = RecapCalendar.GetPeriod(2026, now, Paris);

        // Assert
        Assert.NotNull(period);
        Assert.False(period.IsFinal);
        Assert.Equal(new DateTime(2026, 1, 1), period.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 1), period.EndLocal);
        Assert.Equal(new DateTime(2025, 12, 31, 23, 0, 0), period.StartUtc);
        Assert.Equal(new DateTime(2026, 11, 30, 23, 0, 0), period.EndUtc);
        Assert.Equal(DateTimeKind.Utc, period.EndUtc.Kind);
    }

    [Fact(DisplayName = "preview_period_excludes_listens_of_the_current_day")]
    public void GetPeriod_PreviewMidDecember_EndsAtTodayMidnight()
    {
        // Arrange
        DateTimeOffset now = ParisTime(2026, 12, 15, 18);

        // Act
        RecapPeriod? period = RecapCalendar.GetPeriod(2026, now, Paris);

        // Assert
        Assert.Equal(new DateTime(2026, 12, 15), period!.EndLocal);
    }

    [Fact(DisplayName = "past_year_period_is_final_and_covers_twelve_months")]
    public void GetPeriod_PastYear_Final()
    {
        // Arrange
        DateTimeOffset now = ParisTime(2027, 3, 10);

        // Act
        RecapPeriod? period = RecapCalendar.GetPeriod(2026, now, Paris);

        // Assert
        Assert.True(period!.IsFinal);
        Assert.Equal(new DateTime(2027, 1, 1), period.EndLocal);
    }

    [Theory(DisplayName = "period_is_null_for_years_without_a_recap")]
    [InlineData(2025, 2026, 12)]
    [InlineData(2026, 2026, 6)]
    [InlineData(2028, 2027, 12)]
    public void GetPeriod_NoRecap_Null(int year, int nowYear, int nowMonth)
    {
        // Arrange
        DateTimeOffset now = ParisTime(nowYear, nowMonth, 10);

        // Act
        RecapPeriod? period = RecapCalendar.GetPeriod(year, now, Paris);

        // Assert
        Assert.Null(period);
    }

    [Fact(DisplayName = "first_launch_in_march_2028_freezes_2026_and_2027")]
    public void YearsToFreeze_FirstLaunchMarch2028_BothYears()
    {
        // Arrange
        DateTimeOffset now = ParisTime(2028, 3, 1);

        // Act
        IReadOnlyList<int> years = RecapCalendar.YearsToFreeze(now, Paris, []);

        // Assert
        Assert.Equal([2026, 2027], years);
    }

    [Fact(DisplayName = "years_to_freeze_skips_frozen_years_and_never_goes_below_2026")]
    public void YearsToFreeze_SkipsFrozenAndNeverBefore2026()
    {
        // Arrange
        DateTimeOffset now = ParisTime(2028, 3, 1);

        // Act
        IReadOnlyList<int> years = RecapCalendar.YearsToFreeze(now, Paris, [2026]);
        IReadOnlyList<int> inFirstYear = RecapCalendar.YearsToFreeze(ParisTime(2026, 12, 20), Paris, []);

        // Assert
        Assert.Equal([2027], years);
        Assert.Empty(inFirstYear);
    }
}