namespace Rok.ViewModels.Scrobbling;

/// <summary>Last connection problem of a scrobbling service, shown under its buttons.</summary>
public enum EScrobbleConnectionError
{
    /// <summary>No problem.</summary>
    None = 0,

    /// <summary>The connection could not start or failed (service unreachable, expired request).</summary>
    Failed = 1,

    /// <summary>The ListenBrainz token was rejected.</summary>
    InvalidToken = 3,
}