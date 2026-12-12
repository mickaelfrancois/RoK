using Microsoft.Extensions.Logging;
using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;
using Windows.Security.Credentials;

namespace Rok.Infrastructure.Scrobbling;

/// <summary>Keeps the scrobbling secrets in the Windows <see cref="PasswordVault"/>, one entry per service.</summary>
public sealed class PasswordVaultCredentialStore : IScrobbleCredentialStore
{
    private const string LastFmResource = "Rok.Scrobbling.LastFm";
    private const string ListenBrainzResource = "Rok.Scrobbling.ListenBrainz";

    private readonly ILogger<PasswordVaultCredentialStore> _logger;
    private readonly Lock _lock = new();
    private PasswordVault? _vault;

    /// <summary>Initializes a new instance of the <see cref="PasswordVaultCredentialStore"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public PasswordVaultCredentialStore(ILogger<PasswordVaultCredentialStore> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public string? Get(EScrobbleService service)
    {
        var resource = ResourceOf(service);

        lock (_lock)
        {
            try
            {
                var entries = Vault().FindAllByResource(resource);

                if (entries.Count == 0)
                {
                    return null;
                }

                var credential = entries[0];
                credential.RetrievePassword();

                return string.IsNullOrEmpty(credential.Password) ? null : credential.Password;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "No scrobbling credential available for {Service}", service);

                return null;
            }
        }
    }

    /// <inheritdoc />
    public void Set(EScrobbleService service, string account, string secret)
    {
        var resource = ResourceOf(service);

        lock (_lock)
        {
            var vault = Vault();
            RemoveAll(vault, resource);
            vault.Add(new PasswordCredential(resource, account, secret));
        }
    }

    /// <inheritdoc />
    public bool Remove(EScrobbleService service)
    {
        var resource = ResourceOf(service);

        lock (_lock)
        {
            try
            {
                RemoveAll(Vault(), resource);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not remove the scrobbling credential of {Service}", service);

                return false;
            }
        }
    }

    private static string ResourceOf(EScrobbleService service)
    {
        return service switch
        {
            EScrobbleService.LastFm => LastFmResource,
            EScrobbleService.ListenBrainz => ListenBrainzResource,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, null),
        };
    }

    private static void RemoveAll(PasswordVault vault, string resource)
    {
        IReadOnlyList<PasswordCredential> entries;

        try
        {
            entries = vault.FindAllByResource(resource);
        }
        catch (Exception)
        {
            // FindAllByResource throws when the resource has no entry.
            return;
        }

        foreach (var entry in entries)
        {
            vault.Remove(entry);
        }
    }

    private PasswordVault Vault()
    {
        return _vault ??= new PasswordVault();
    }
}