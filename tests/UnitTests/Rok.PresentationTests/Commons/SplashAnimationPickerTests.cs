using Rok.Commons;

namespace Rok.PresentationTests.Commons;

public class SplashAnimationPickerTests
{
    [Theory(DisplayName = "Pick should play the signature animation when the first roll is below 0.9")]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(0.8999)]
    public void Pick_ShouldPlaySignature_WhenFirstRollIsBelowThreshold(double firstRoll)
    {
        // Arrange
        Func<double> rolls = Sequence(firstRoll, 0.99);

        // Act
        SplashAnimation animation = SplashAnimationPicker.Pick(rolls);

        // Assert
        Assert.Equal(SplashAnimation.BeatDrop, animation);
    }

    [Theory(DisplayName = "Pick should split the variants by thirds of the second roll when the first roll reaches 0.9")]
    [InlineData(0.9, 0.0, SplashAnimation.EqualizerSlam)]
    [InlineData(0.95, 0.33, SplashAnimation.EqualizerSlam)]
    [InlineData(0.9, 0.34, SplashAnimation.Shockwave)]
    [InlineData(0.99, 0.66, SplashAnimation.Shockwave)]
    [InlineData(0.9, 0.67, SplashAnimation.VolumeRamp)]
    [InlineData(0.9999, 0.9999, SplashAnimation.VolumeRamp)]
    public void Pick_ShouldSplitVariantsByThirds_WhenFirstRollReachesThreshold(double firstRoll, double secondRoll, SplashAnimation expected)
    {
        // Arrange
        Func<double> rolls = Sequence(firstRoll, secondRoll);

        // Act
        SplashAnimation animation = SplashAnimationPicker.Pick(rolls);

        // Assert
        Assert.Equal(expected, animation);
    }

    [Fact(DisplayName = "Pick should play the signature about nine times out of ten over many launches")]
    public void Pick_ShouldPlaySignatureNineTimesOutOfTen_OverManyLaunches()
    {
        // Arrange
        Random random = new(20261214);
        const int launches = 100_000;

        // Act
        Dictionary<SplashAnimation, int> counts = Enumerable.Range(0, launches)
            .Select(_ => SplashAnimationPicker.Pick(random.NextDouble))
            .GroupBy(animation => animation)
            .ToDictionary(group => group.Key, group => group.Count());

        // Assert
        Assert.InRange(counts.GetValueOrDefault(SplashAnimation.BeatDrop) / (double)launches, 0.88, 0.92);
        Assert.InRange(counts.GetValueOrDefault(SplashAnimation.EqualizerSlam) / (double)launches, 0.025, 0.042);
        Assert.InRange(counts.GetValueOrDefault(SplashAnimation.Shockwave) / (double)launches, 0.025, 0.042);
        Assert.InRange(counts.GetValueOrDefault(SplashAnimation.VolumeRamp) / (double)launches, 0.025, 0.042);
    }

    private static Func<double> Sequence(params double[] rolls)
    {
        Queue<double> queue = new(rolls);

        return () => queue.Dequeue();
    }
}