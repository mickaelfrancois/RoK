namespace Rok.Application.Features.Scrobbling;

/// <summary>Result of <see cref="ILastFmAuthClient.GetSessionAsync"/>.</summary>
/// <param name="Status">Outcome of the exchange.</param>
/// <param name="SessionKey">Session key, set only when <paramref name="Status"/> is <see cref="ELastFmSessionStatus.Connected"/>.</param>
/// <param name="UserName">Last.fm user name, set only when <paramref name="Status"/> is <see cref="ELastFmSessionStatus.Connected"/>.</param>
public sealed record LastFmSessionResult(ELastFmSessionStatus Status, string? SessionKey = null, string? UserName = null)
{
    /// <summary>The user is waiting to authorize the token.</summary>
    public static LastFmSessionResult Pending { get; } = new(ELastFmSessionStatus.Pending);

    /// <summary>The exchange failed.</summary>
    public static LastFmSessionResult Failed { get; } = new(ELastFmSessionStatus.Failed);

    /// <summary>Creates the result of a successful exchange.</summary>
    /// <param name="sessionKey">Session key issued by Last.fm.</param>
    /// <param name="userName">Last.fm user name.</param>
    /// <returns>A connected result.</returns>
    public static LastFmSessionResult Connected(string sessionKey, string userName) =>
        new(ELastFmSessionStatus.Connected, sessionKey, userName);
}