namespace Rok.ViewModels.Track.Services;

/// <summary>Relays the score updates of a track to every live row displaying it, through a single messenger subscription.</summary>
public interface ITrackScoreRegistry
{
    /// <summary>Number of entries held by the index, live or dead. Exposed for tests.</summary>
    int EntryCount { get; }

    /// <summary>Registers a row for the score updates of a track. Ignored when <paramref name="trackId"/> is not positive.</summary>
    void Register(long trackId, ITrackScoreTarget target);

    /// <summary>Stops relaying the score updates of a track to a row.</summary>
    void Unregister(long trackId, ITrackScoreTarget target);
}