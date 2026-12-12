namespace Rok.Domain.Enums;

/// <summary>Remote service that receives scrobbles. Values are persisted in the scrobble queue.</summary>
public enum EScrobbleService
{
    /// <summary>Last.fm.</summary>
    LastFm = 1,

    /// <summary>ListenBrainz.</summary>
    ListenBrainz = 2,
}