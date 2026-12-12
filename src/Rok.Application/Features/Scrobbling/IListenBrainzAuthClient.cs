namespace Rok.Application.Features.Scrobbling;

/// <summary>Validates ListenBrainz user tokens.</summary>
public interface IListenBrainzAuthClient
{
    /// <summary>Checks a user token against ListenBrainz.</summary>
    /// <param name="token">User token to check.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The user name when the token is valid, otherwise <see langword="null"/> (invalid token or network failure).</returns>
    Task<string?> ValidateTokenAsync(string token, CancellationToken ct);
}