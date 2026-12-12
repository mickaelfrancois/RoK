using System.Collections.Concurrent;
using CleanArch.DevKit.Guards;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Messages;
using Rok.Domain.Enums;

namespace Rok.Application.Features.Scrobbling;

/// <summary>
/// Connects and disconnects the scrobbling accounts and exposes their state. The state is cached after the first read
/// of the credential store and updated on every connection change, so hot paths never touch the store twice.
/// </summary>
public sealed class ScrobbleAccountService
{
    private readonly IScrobbleCredentialStore _credentials;
    private readonly IAppOptions _options;
    private readonly ILastFmAuthClient _lastFmAuth;
    private readonly IListenBrainzAuthClient _listenBrainzAuth;
    private readonly IScrobbleQueueRepository _queue;
    private readonly IMessenger _messenger;
    private readonly ILogger<ScrobbleAccountService> _logger;
    private readonly ConcurrentDictionary<EScrobbleService, EScrobbleAccountState> _states = new();
    private string? _pendingLastFmToken;

    /// <summary>Initializes a new instance of the <see cref="ScrobbleAccountService"/> class.</summary>
    /// <param name="credentials">Secret store.</param>
    /// <param name="options">Application options.</param>
    /// <param name="lastFmAuth">Last.fm authentication client.</param>
    /// <param name="listenBrainzAuth">ListenBrainz token validator.</param>
    /// <param name="queue">Scrobble queue, purged on disconnection.</param>
    /// <param name="messenger">Messenger.</param>
    /// <param name="logger">Logger.</param>
    public ScrobbleAccountService(
        IScrobbleCredentialStore credentials,
        IAppOptions options,
        ILastFmAuthClient lastFmAuth,
        IListenBrainzAuthClient listenBrainzAuth,
        IScrobbleQueueRepository queue,
        IMessenger messenger,
        ILogger<ScrobbleAccountService> logger)
    {
        _credentials = Guard.NotNull(credentials);
        _options = Guard.NotNull(options);
        _lastFmAuth = Guard.NotNull(lastFmAuth);
        _listenBrainzAuth = Guard.NotNull(listenBrainzAuth);
        _queue = Guard.NotNull(queue);
        _messenger = Guard.NotNull(messenger);
        _logger = Guard.NotNull(logger);
    }

    /// <summary>Gets the state of a service account.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <returns>The cached state; the first call reads the credential store.</returns>
    public EScrobbleAccountState GetState(EScrobbleService service) =>
        _states.GetOrAdd(service, s => _credentials.Get(s) is null ? EScrobbleAccountState.Disconnected : EScrobbleAccountState.Connected);

    /// <summary>Tells whether the user switched scrobbling on for a service.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <returns><see langword="true"/> when scrobbling is enabled in the options.</returns>
    public bool IsEnabled(EScrobbleService service) => service switch
    {
        EScrobbleService.LastFm => _options.LastFmScrobblingEnabled,
        EScrobbleService.ListenBrainz => _options.ListenBrainzScrobblingEnabled,
        _ => false,
    };

    /// <summary>Gets the user name of the linked account.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <returns>The user name, or <see langword="null"/> when none is known.</returns>
    public string? GetUserName(EScrobbleService service) => service switch
    {
        EScrobbleService.LastFm => _options.LastFmUserName,
        EScrobbleService.ListenBrainz => _options.ListenBrainzUserName,
        _ => null,
    };

    /// <summary>First step of the Last.fm connection: gets a request token and the page where the user authorizes it.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The authorization URL, or <see langword="null"/> when Last.fm is not configured or unreachable.</returns>
    public async Task<string?> BeginLastFmAuthAsync(CancellationToken ct)
    {
        string? token = await _lastFmAuth.GetTokenAsync(ct);

        if (string.IsNullOrEmpty(token))
            return null;

        string url = _lastFmAuth.GetAuthorizeUrl(token);

        if (string.IsNullOrEmpty(url))
            return null;

        _pendingLastFmToken = token;

        return url;
    }

    /// <summary>Second step of the Last.fm connection: exchanges the authorized token for a session and stores it.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see cref="ELastFmSessionStatus.Pending"/> while the user has not authorized the token (call again), otherwise connected or failed.</returns>
    public async Task<ELastFmSessionStatus> CompleteLastFmAuthAsync(CancellationToken ct)
    {
        string? token = _pendingLastFmToken;

        if (token is null)
            return ELastFmSessionStatus.Failed;

        LastFmSessionResult result = await _lastFmAuth.GetSessionAsync(token, ct);

        switch (result.Status)
        {
            case ELastFmSessionStatus.Connected when !string.IsNullOrEmpty(result.SessionKey) && !string.IsNullOrEmpty(result.UserName):
                _pendingLastFmToken = null;
                await PurgeIfOtherAccountAsync(EScrobbleService.LastFm, result.UserName, ct);
                _credentials.Set(EScrobbleService.LastFm, result.UserName, result.SessionKey);
                _options.LastFmUserName = result.UserName;
                SetState(EScrobbleService.LastFm, EScrobbleAccountState.Connected);

                return ELastFmSessionStatus.Connected;

            case ELastFmSessionStatus.Pending:
                return ELastFmSessionStatus.Pending;

            default:
                _pendingLastFmToken = null;

                return ELastFmSessionStatus.Failed;
        }
    }

    /// <summary>Connects ListenBrainz with a user token, after checking it.</summary>
    /// <param name="token">User token.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the token is valid and stored; nothing is written otherwise.</returns>
    public async Task<bool> ConnectListenBrainzAsync(string token, CancellationToken ct)
    {
        string trimmed = token?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
            return false;

        string? userName = await _listenBrainzAuth.ValidateTokenAsync(trimmed, ct);

        if (string.IsNullOrEmpty(userName))
            return false;

        await PurgeIfOtherAccountAsync(EScrobbleService.ListenBrainz, userName, ct);
        _credentials.Set(EScrobbleService.ListenBrainz, userName, trimmed);
        _options.ListenBrainzUserName = userName;
        SetState(EScrobbleService.ListenBrainz, EScrobbleAccountState.Connected);

        return true;
    }

    /// <summary>Disconnects a service: removes the secret and the user name, and purges its queued listens.</summary>
    /// <param name="service">Scrobbling service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the account is disconnected; <see langword="false"/> when the secret could not be removed, in which case nothing else changes.</returns>
    public async Task<bool> DisconnectAsync(EScrobbleService service, CancellationToken ct)
    {
        if (!_credentials.Remove(service))
        {
            _logger.LogWarning("Scrobbling: {Service} could not be disconnected, its secret is still stored", service);

            return false;
        }

        switch (service)
        {
            case EScrobbleService.LastFm:
                _options.LastFmUserName = null;
                _pendingLastFmToken = null;
                break;

            case EScrobbleService.ListenBrainz:
                _options.ListenBrainzUserName = null;
                break;
        }

        SetState(service, EScrobbleAccountState.Disconnected);

        int purged = await _queue.PurgeAsync(service, ct);
        _logger.LogInformation("Scrobbling: {Service} disconnected, {Count} queued listens purged", service, purged);

        return true;
    }

    private async Task PurgeIfOtherAccountAsync(EScrobbleService service, string newUserName, CancellationToken ct)
    {
        string? previous = GetUserName(service);

        if (string.IsNullOrEmpty(previous) || string.Equals(previous, newUserName, StringComparison.OrdinalIgnoreCase))
            return;

        int purged = await _queue.PurgeAsync(service, ct);
        _logger.LogInformation("Scrobbling: {Service} reconnected with another account, {Count} queued listens of the previous one purged", service, purged);
    }

    /// <summary>Flags a service whose credentials were rejected. The queue is kept until the user connects again.</summary>
    /// <param name="service">Scrobbling service.</param>
    public void MarkReconnectRequired(EScrobbleService service)
    {
        if (GetState(service) != EScrobbleAccountState.Connected)
            return;

        _logger.LogWarning("Scrobbling: {Service} rejected the stored credentials, reconnection required", service);
        SetState(service, EScrobbleAccountState.ReconnectRequired);
    }

    private void SetState(EScrobbleService service, EScrobbleAccountState state)
    {
        _states[service] = state;
        _messenger.Send(new ScrobbleAccountStateChanged(service, state));
    }
}