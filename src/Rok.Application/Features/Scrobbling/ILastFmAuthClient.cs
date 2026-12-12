namespace Rok.Application.Features.Scrobbling;

/// <summary>Runs the Last.fm desktop authentication flow (token, browser authorization, session).</summary>
public interface ILastFmAuthClient
{
    /// <summary>Asks Last.fm for a request token.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The token, or <see langword="null"/> on failure or when the application is not configured.</returns>
    Task<string?> GetTokenAsync(CancellationToken ct);

    /// <summary>Builds the page where the user authorizes a request token.</summary>
    /// <param name="token">Request token returned by <see cref="GetTokenAsync"/>.</param>
    /// <returns>The authorization URL, or an empty string when the application is not configured.</returns>
    string GetAuthorizeUrl(string token);

    /// <summary>Exchanges an authorized request token for a session.</summary>
    /// <param name="token">Request token returned by <see cref="GetTokenAsync"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, a pending result while the user has not authorized the token, or a failure.</returns>
    Task<LastFmSessionResult> GetSessionAsync(string token, CancellationToken ct);
}