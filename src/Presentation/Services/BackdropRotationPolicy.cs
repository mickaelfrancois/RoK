namespace Rok.Services;

/// <summary>
/// Decides when the full screen view may fade to another backdrop, and which one.
/// </summary>
public static class BackdropRotationPolicy
{
    /// <summary>
    /// Minimum time a backdrop stays on screen, and minimum time left in the track for a change.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Returns true when there is another backdrop to show, the current one has been visible long enough
    /// and the track is not about to end.
    /// </summary>
    public static bool ShouldRotate(int backdropCount, TimeSpan remaining, TimeSpan sinceLastChange)
    {
        if (backdropCount < 2)
            return false;

        if (remaining <= Interval)
            return false;

        return sinceLastChange >= Interval;
    }

    /// <summary>
    /// Returns the index of the next backdrop, never the current one when there are at least two.
    /// </summary>
    /// <param name="backdropCount">Number of backdrops available.</param>
    /// <param name="currentIndex">Index shown now, or -1 when none is shown.</param>
    /// <param name="roll">A random value in [0, backdropCount - 1) when a backdrop is shown, in [0, backdropCount) otherwise.</param>
    public static int PickNextIndex(int backdropCount, int currentIndex, int roll)
    {
        if (backdropCount <= 1 || currentIndex < 0 || currentIndex >= backdropCount)
            return roll;

        return roll >= currentIndex ? roll + 1 : roll;
    }
}