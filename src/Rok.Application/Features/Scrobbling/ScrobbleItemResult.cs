namespace Rok.Application.Features.Scrobbling;

/// <summary>Result of sending one listen.</summary>
/// <param name="Outcome">What to do with the queued listen.</param>
/// <param name="Reason">Why the listen was dropped, when <paramref name="Outcome"/> is <see cref="EScrobbleOutcome.Dropped"/>.</param>
public sealed record ScrobbleItemResult(EScrobbleOutcome Outcome, string? Reason = null)
{
    /// <summary>The listen was accepted.</summary>
    public static ScrobbleItemResult Accepted { get; } = new(EScrobbleOutcome.Accepted);

    /// <summary>The send failed for a transient reason.</summary>
    public static ScrobbleItemResult Retry { get; } = new(EScrobbleOutcome.Retry);

    /// <summary>Creates a result for a listen the service will never accept.</summary>
    /// <param name="reason">Why the listen is dropped.</param>
    /// <returns>A dropped result.</returns>
    public static ScrobbleItemResult Dropped(string reason) => new(EScrobbleOutcome.Dropped, reason);
}