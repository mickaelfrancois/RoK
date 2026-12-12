using Rok.Domain.Enums;

namespace Rok.Application.Features.Scrobbling;

/// <summary>Stores the secret (Last.fm session key or ListenBrainz token) of each scrobbling service.</summary>
public interface IScrobbleCredentialStore
{
    /// <summary>Gets the secret stored for a service.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <returns>The secret, or <see langword="null"/> when none is stored or it cannot be read.</returns>
    string? Get(EScrobbleService service);

    /// <summary>Stores the secret of a service, replacing any previous entry.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <param name="account">User name of the account.</param>
    /// <param name="secret">Secret to store.</param>
    void Set(EScrobbleService service, string account, string secret);

    /// <summary>Removes the secret of a service. Does nothing when none is stored.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <returns><see langword="true"/> when no secret remains for the service; <see langword="false"/> when the removal failed.</returns>
    bool Remove(EScrobbleService service);
}