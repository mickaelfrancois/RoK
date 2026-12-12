namespace Rok.Application.Features.Scrobbling;

/// <summary>State of the account linked to a scrobbling service.</summary>
public enum EScrobbleAccountState
{
    /// <summary>No account is linked.</summary>
    Disconnected = 0,

    /// <summary>An account is linked and its credentials are accepted.</summary>
    Connected = 1,

    /// <summary>The service rejected the stored credentials: the user must connect again. Queued listens are kept.</summary>
    ReconnectRequired = 2,
}