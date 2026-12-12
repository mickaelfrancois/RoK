namespace Rok.Application.Features.Scrobbling;

/// <summary>Decides whether a listen counts as a scrobble.</summary>
public static class ScrobbleRule
{
    private const long MinimumTrackSeconds = 30;
    private const double MaximumRequiredSeconds = 240;

    /// <summary>
    /// A track is scrobbled when it lasts more than 30 seconds and was played for at least half of its duration, or 4 minutes, whichever comes first.
    /// </summary>
    /// <param name="totalSeconds">Duration of the track.</param>
    /// <param name="playedSeconds">Time actually played.</param>
    public static bool IsEligible(long totalSeconds, long playedSeconds)
    {
        if (totalSeconds <= MinimumTrackSeconds)
            return false;

        return playedSeconds >= Math.Min(totalSeconds / 2.0, MaximumRequiredSeconds);
    }
}