namespace Rok.Services;

/// <summary>
/// Converts a track tempo into the half period of the full screen halo breathing.
/// </summary>
public static class HaloTempoPolicy
{
    /// <summary>
    /// Half period of the breathing when no usable tempo is known.
    /// </summary>
    public static readonly TimeSpan DefaultHalfPeriod = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Minimum beat detection confidence (inclusive) for a tempo to be used.
    /// </summary>
    public const double MinConfidence = 0.3;

    /// <summary>
    /// Lower bound of the displayed tempo, in beats per minute.
    /// </summary>
    public const double MinBpm = 60;

    /// <summary>
    /// Upper bound of the displayed tempo, in beats per minute.
    /// </summary>
    public const double MaxBpm = 140;

    /// <summary>
    /// Returns the half period of the breathing: one beat of the tempo folded into [MinBpm, MaxBpm],
    /// or <see cref="DefaultHalfPeriod"/> when the tempo or its confidence is unusable.
    /// </summary>
    /// <param name="bpm">Detected tempo in beats per minute, or null when unknown.</param>
    /// <param name="confidence">Detection confidence, or null when it comes from a file tag (treated as 1).</param>
    public static TimeSpan GetHalfPeriod(double? bpm, double? confidence)
    {
        if (bpm is not > 0 || !double.IsFinite(bpm.Value))
            return DefaultHalfPeriod;

        double effectiveConfidence = confidence ?? 1;

        if (double.IsNaN(effectiveConfidence) || effectiveConfidence < MinConfidence)
            return DefaultHalfPeriod;

        double folded = bpm.Value;

        while (folded > MaxBpm)
            folded /= 2;

        while (folded < MinBpm)
            folded *= 2;

        return TimeSpan.FromSeconds(60 / folded);
    }
}