namespace Rok.Commons;

/// <summary>
/// Animations the splash screen can play at startup.
/// </summary>
public enum SplashAnimation
{
    /// <summary>Signature animation: the logo beats twice, then the words slam in.</summary>
    BeatDrop,

    /// <summary>Equalizer bars bounce under the logo, then the words slam in.</summary>
    EqualizerSlam,

    /// <summary>The logo sends sound waves, the words slide towards each other.</summary>
    Shockwave,

    /// <summary>Letters appear one by one, the ones of "Loud" grow louder.</summary>
    VolumeRamp
}

/// <summary>
/// Picks the splash animation played at startup: mostly the signature one, rarely a variant.
/// </summary>
public static class SplashAnimationPicker
{
    /// <summary>
    /// Picks the animation to play.
    /// </summary>
    /// <param name="nextRoll">
    /// Returns a uniform random number in [0, 1) at each call.
    /// The first roll chooses between the signature and a variant: below 0.9 it is <see cref="SplashAnimation.BeatDrop"/>.
    /// Otherwise a second roll chooses the variant by thirds: <see cref="SplashAnimation.EqualizerSlam"/>,
    /// <see cref="SplashAnimation.Shockwave"/>, then <see cref="SplashAnimation.VolumeRamp"/>.
    /// </param>
    public static SplashAnimation Pick(Func<double> nextRoll)
    {
        ArgumentNullException.ThrowIfNull(nextRoll);

        if (nextRoll() < SignatureShare)
            return SplashAnimation.BeatDrop;

        int variantIndex = Math.Min((int)(nextRoll() * Variants.Length), Variants.Length - 1);

        return Variants[variantIndex];
    }

    private const double SignatureShare = 0.9;

    private static readonly SplashAnimation[] Variants =
    [
        SplashAnimation.EqualizerSlam,
        SplashAnimation.Shockwave,
        SplashAnimation.VolumeRamp
    ];
}