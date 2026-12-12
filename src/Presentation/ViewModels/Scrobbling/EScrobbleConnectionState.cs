namespace Rok.ViewModels.Scrobbling;

/// <summary>State of a scrobbling account as shown in the options.</summary>
public enum EScrobbleConnectionState
{
    /// <summary>No account is linked.</summary>
    Disconnected = 0,

    /// <summary>A connection is in progress.</summary>
    Connecting = 1,

    /// <summary>An account is linked.</summary>
    Connected = 2,

    /// <summary>The service rejected the stored credentials: the user must connect again.</summary>
    ReconnectRequired = 3,
}