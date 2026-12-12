namespace Rok.Application.Features.Scrobbling;

/// <summary>Outcome of sending one queued listen to a scrobbling service.</summary>
public enum EScrobbleOutcome
{
    /// <summary>The service accepted the listen.</summary>
    Accepted = 0,

    /// <summary>The service will never accept the listen: remove it from the queue.</summary>
    Dropped = 1,

    /// <summary>The send failed for a transient reason: keep the listen and try again later.</summary>
    Retry = 2,
}