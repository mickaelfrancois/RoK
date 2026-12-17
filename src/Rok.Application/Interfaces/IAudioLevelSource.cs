using Rok.Application.Player;

namespace Rok.Application.Interfaces;

/// <summary>Exposes the loudness of the audio being heard right now, to drive visuals that follow the music.</summary>
public interface IAudioLevelSource
{
    /// <summary>Gets the level of the audio heard at this instant.</summary>
    /// <param name="level">The level, when something is heard.</param>
    /// <returns><see langword="false"/> when nothing is heard: stopped, paused, stale level or no active playback.</returns>
    bool TryGetLevel(out AudioLevel level);
}