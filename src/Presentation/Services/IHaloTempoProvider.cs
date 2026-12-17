namespace Rok.Services;

/// <summary>
/// Reads the tempo of a track and converts it into the half period of the full screen halo breathing.
/// </summary>
public interface IHaloTempoProvider
{
    /// <summary>
    /// Gets the half period of the halo breathing for a track, off the calling thread.
    /// Falls back to <see cref="HaloTempoPolicy.DefaultHalfPeriod"/> when no usable tempo exists or the read fails.
    /// </summary>
    /// <param name="trackId">Identifier of the track.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    Task<TimeSpan> GetHalfPeriodAsync(long trackId, CancellationToken ct);
}