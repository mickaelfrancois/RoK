using Rok.Application.Player;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class HaloPulseTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);

    private static HaloFrame Run(HaloPulse pulse, AudioLevel? level, TimeSpan from, int frames, out TimeSpan end)
    {
        HaloFrame last = default;
        TimeSpan now = from;

        for (int i = 0; i < frames; i++)
        {
            now += Frame;
            last = pulse.Next(level, now);
        }

        end = now;

        return last;
    }

    [Fact(DisplayName = "constant_loud_level_converges_to_the_top_of_the_bounds")]
    public void Next_WithConstantLoudLevel_ConvergesToMaxBounds()
    {
        // Arrange
        HaloPulse pulse = new();

        // Act
        HaloFrame result = Run(pulse, new AudioLevel(0.5f, 0.5f), TimeSpan.Zero, 120, out _);

        // Assert
        Assert.Equal(HaloPulse.MaxBlur, result.BlurRadius, 0.5);
        Assert.Equal(HaloPulse.MaxOpacity, result.ShadowOpacity, 0.01);
        Assert.True(result.BlurRadius <= HaloPulse.MaxBlur);
        Assert.True(result.ShadowOpacity <= HaloPulse.MaxOpacity);
    }

    [Fact(DisplayName = "alternating_loud_and_quiet_levels_make_the_halo_vary")]
    public void Next_WithAlternatingLevels_VariesTheBlur()
    {
        // Arrange
        HaloPulse pulse = new();
        AudioLevel loud = new(0.5f, 0.5f);
        AudioLevel quiet = new(0.005f, 0.005f);
        TimeSpan now = TimeSpan.Zero;

        // Act
        HaloFrame high = Run(pulse, loud, now, 20, out now);
        HaloFrame low = Run(pulse, quiet, now, 40, out now);

        // Assert
        Assert.True(high.BlurRadius - low.BlurRadius > 10);
    }

    [Fact(DisplayName = "attack_is_faster_than_release")]
    public void Next_AttackReachesTargetFasterThanRelease()
    {
        // Arrange
        HaloPulse rising = new();
        rising.Next(new AudioLevel(0.005f, 0.005f), TimeSpan.Zero);
        HaloPulse falling = new();
        falling.Next(new AudioLevel(0.5f, 0.5f), TimeSpan.Zero);

        // Act
        HaloFrame afterAttack = Run(rising, new AudioLevel(0.5f, 0.5f), TimeSpan.Zero, 5, out _);
        HaloFrame afterRelease = Run(falling, new AudioLevel(0.005f, 0.005f), TimeSpan.Zero, 5, out _);

        // Assert
        double risenShare = (afterAttack.BlurRadius - HaloPulse.MinBlur) / (HaloPulse.MaxBlur - HaloPulse.MinBlur);
        double fallenShare = (HaloPulse.MaxBlur - afterRelease.BlurRadius) / (HaloPulse.MaxBlur - HaloPulse.MinBlur);
        Assert.True(risenShare > fallenShare);
    }

    [Fact(DisplayName = "losing_the_signal_fades_without_a_jump_to_the_breathing")]
    public void Next_WhenSignalIsLost_ChangesSmoothlyThenBreathes()
    {
        // Arrange
        HaloPulse pulse = new();
        HaloFrame before = Run(pulse, new AudioLevel(0.5f, 0.5f), TimeSpan.Zero, 120, out TimeSpan now);

        // Act
        HaloFrame first = pulse.Next(null, now + Frame);
        HaloFrame settled = Run(pulse, null, now + Frame, 600, out _);

        // Assert
        Assert.True(Math.Abs(first.BlurRadius - before.BlurRadius) < 4);
        Assert.InRange(settled.BlurRadius, HaloPulse.BreathMinBlur - 0.01f, HaloPulse.BreathMaxBlur + 0.01f);
    }

    [Fact(DisplayName = "without_signal_the_halo_breathes_with_a_four_second_period")]
    public void Next_WithoutSignal_OscillatesWithinBreathingBounds()
    {
        // Arrange
        HaloPulse pulse = new();
        float min = float.MaxValue;
        float max = float.MinValue;
        TimeSpan now = TimeSpan.Zero;
        pulse.Next(null, now);
        float atEightSeconds = 0;
        float atTwelveSeconds = 0;

        // Act
        for (int i = 1; i <= 750; i++)
        {
            now += TimeSpan.FromMilliseconds(16);
            float blur = pulse.Next(null, now).BlurRadius;
            min = Math.Min(min, blur);
            max = Math.Max(max, blur);

            if (i == 500)
                atEightSeconds = blur;

            if (i == 750)
                atTwelveSeconds = blur;
        }

        // Assert
        Assert.InRange(min, HaloPulse.BreathMinBlur - 0.01f, HaloPulse.BreathMaxBlur);
        Assert.InRange(max, HaloPulse.BreathMinBlur, HaloPulse.BreathMaxBlur + 0.01f);
        Assert.True(max - min > 20);
        Assert.Equal(atEightSeconds, atTwelveSeconds, 0.5);
    }

    [Fact(DisplayName = "quiet_constant_level_still_drives_the_halo_high")]
    public void Next_WithQuietConstantLevel_AdaptsToTheLevel()
    {
        // Arrange
        HaloPulse pulse = new();

        // Act
        HaloFrame result = Run(pulse, new AudioLevel(0.01f, 0.01f), TimeSpan.Zero, 200, out _);

        // Assert
        Assert.True(result.BlurRadius > HaloPulse.MinBlur + (0.8f * (HaloPulse.MaxBlur - HaloPulse.MinBlur)));
    }

    [Theory(DisplayName = "invalid_inputs_give_a_finite_bounded_frame")]
    [InlineData(float.NaN, float.NaN, 16)]
    [InlineData(-1f, -2f, 16)]
    [InlineData(float.PositiveInfinity, 0.5f, 16)]
    [InlineData(0.5f, 0.5f, 0)]
    [InlineData(0.5f, 0.5f, -50)]
    public void Next_WithInvalidInputs_ReturnsFiniteBoundedFrame(float rms, float bass, int stepMs)
    {
        // Arrange
        HaloPulse pulse = new();
        pulse.Next(new AudioLevel(0.5f, 0.5f), TimeSpan.FromSeconds(1));

        // Act
        HaloFrame result = pulse.Next(new AudioLevel(rms, bass), TimeSpan.FromSeconds(1) + TimeSpan.FromMilliseconds(stepMs));

        // Assert
        Assert.True(float.IsFinite(result.BlurRadius));
        Assert.True(float.IsFinite(result.ShadowOpacity));
        Assert.InRange(result.BlurRadius, HaloPulse.MinBlur, HaloPulse.MaxBlur);
        Assert.InRange(result.ShadowOpacity, HaloPulse.MinOpacity, HaloPulse.MaxOpacity);
    }
}