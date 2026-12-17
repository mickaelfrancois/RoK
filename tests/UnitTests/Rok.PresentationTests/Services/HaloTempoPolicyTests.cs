using Rok.Services;

namespace Rok.PresentationTests.Services;

public class HaloTempoPolicyTests
{
    [Fact(DisplayName = "nominal_tempo_gives_one_beat_half_period")]
    public void GetHalfPeriod_WithNominalTempo_ReturnsOneBeat()
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(120, 0.9);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(0.5), result);
    }

    [Theory(DisplayName = "range_bounds_are_not_folded")]
    [InlineData(60, 1.0)]
    [InlineData(140, 60.0 / 140)]
    public void GetHalfPeriod_AtRangeBounds_IsNotFolded(double bpm, double expectedSeconds)
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(bpm, 1);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), result);
    }

    [Theory(DisplayName = "fast_tempo_is_halved_into_range")]
    [InlineData(170, 85)]
    [InlineData(300, 75)]
    public void GetHalfPeriod_AboveRange_FoldsByDivision(double bpm, double folded)
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(bpm, 1);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(60 / folded), result);
    }

    [Theory(DisplayName = "slow_tempo_is_doubled_into_range")]
    [InlineData(45, 90)]
    [InlineData(20, 80)]
    public void GetHalfPeriod_BelowRange_FoldsByMultiplication(double bpm, double folded)
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(bpm, 1);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(60 / folded), result);
    }

    [Fact(DisplayName = "missing_tempo_falls_back_to_default")]
    public void GetHalfPeriod_WithNullBpm_ReturnsDefault()
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(null, 1);

        // Assert
        Assert.Equal(HaloTempoPolicy.DefaultHalfPeriod, result);
        Assert.Equal(TimeSpan.FromSeconds(2), result);
    }

    [Theory(DisplayName = "invalid_tempo_falls_back_to_default")]
    [InlineData(0)]
    [InlineData(-120)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void GetHalfPeriod_WithInvalidBpm_ReturnsDefault(double bpm)
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(bpm, 1);

        // Assert
        Assert.Equal(HaloTempoPolicy.DefaultHalfPeriod, result);
    }

    [Theory(DisplayName = "low_or_invalid_confidence_falls_back_to_default")]
    [InlineData(HaloTempoPolicy.MinConfidence - 0.01)]
    [InlineData(double.NaN)]
    public void GetHalfPeriod_WithUnusableConfidence_ReturnsDefault(double confidence)
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(120, confidence);

        // Assert
        Assert.Equal(HaloTempoPolicy.DefaultHalfPeriod, result);
    }

    [Fact(DisplayName = "confidence_at_threshold_is_accepted")]
    public void GetHalfPeriod_WithConfidenceAtThreshold_UsesTempo()
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(120, HaloTempoPolicy.MinConfidence);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(0.5), result);
    }

    [Fact(DisplayName = "missing_confidence_is_treated_as_full_confidence")]
    public void GetHalfPeriod_WithNullConfidence_UsesTempo()
    {
        // Arrange
        // Act
        TimeSpan result = HaloTempoPolicy.GetHalfPeriod(100, null);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(0.6), result);
    }
}