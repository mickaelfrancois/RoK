namespace Rok.Application.Features.Scrobbling;

/// <summary>Outcome of exchanging a Last.fm request token for a session.</summary>
public enum ELastFmSessionStatus
{
    /// <summary>The user authorized the token and a session was issued.</summary>
    Connected,

    /// <summary>The user has not authorized the token yet (Last.fm error 14): ask again later.</summary>
    Pending,

    /// <summary>The exchange failed (invalid or expired token, network failure, application not configured).</summary>
    Failed,
}