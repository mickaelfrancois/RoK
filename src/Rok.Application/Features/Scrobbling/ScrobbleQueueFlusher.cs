using System.Collections.Concurrent;
using CleanArch.DevKit.Guards;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Messages;
using Rok.Domain.Enums;

namespace Rok.Application.Features.Scrobbling;

/// <summary>
/// Sends the persistent scrobble queue to each connected service, one pass at a time. A failed send keeps the rows,
/// delays the next try of that service (30 s, doubling up to 30 min). An attempt is counted only when part of a batch
/// failed (the other rows were accepted or refused) while the network was up; a batch that fails as a whole is a service
/// problem and counts nothing. A row that kept failing for <see cref="MaxAttempts"/> such attempts is dropped and logged. Rows older than
/// <see cref="LastFmMaxAge"/> are dropped before a Last.fm send, since Last.fm refuses them.
/// </summary>
public sealed class ScrobbleQueueFlusher : IScrobbleQueueFlusher, IDisposable
{
    /// <summary>Number of failed attempts, with the network up, after which a queued listen is abandoned.</summary>
    internal const int MaxAttempts = 25;

    internal static readonly TimeSpan LastFmMaxAge = TimeSpan.FromDays(14);
    internal static readonly TimeSpan InitialBackoff = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(30);

    private readonly IScrobbleQueueRepository _queue;
    private readonly IReadOnlyList<IScrobbleServiceClient> _clients;
    private readonly ScrobbleAccountService _accounts;
    private readonly INetworkStatusProvider _network;
    private readonly IMessenger _messenger;
    private readonly TimeProvider _time;
    private readonly ILogger<ScrobbleQueueFlusher> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<EScrobbleService, DateTimeOffset> _blockedUntil = new();
    private readonly ConcurrentDictionary<EScrobbleService, int> _failures = new();
    private readonly ConcurrentDictionary<EScrobbleService, ITimer> _timers = new();
    private IDisposable? _accountSubscription;
    private int _requested;
    private int _started;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="ScrobbleQueueFlusher"/> class.</summary>
    /// <param name="queue">Persistent queue.</param>
    /// <param name="clients">Service clients, one per service.</param>
    /// <param name="accounts">Account state.</param>
    /// <param name="network">Network status.</param>
    /// <param name="messenger">Messenger.</param>
    /// <param name="time">Time source.</param>
    /// <param name="logger">Logger.</param>
    public ScrobbleQueueFlusher(
        IScrobbleQueueRepository queue,
        IEnumerable<IScrobbleServiceClient> clients,
        ScrobbleAccountService accounts,
        INetworkStatusProvider network,
        IMessenger messenger,
        TimeProvider time,
        ILogger<ScrobbleQueueFlusher> logger)
    {
        _queue = Guard.NotNull(queue);
        _clients = [.. Guard.NotNull(clients)];
        _accounts = Guard.NotNull(accounts);
        _network = Guard.NotNull(network);
        _messenger = Guard.NotNull(messenger);
        _time = Guard.NotNull(time);
        _logger = Guard.NotNull(logger);
    }

    /// <summary>Gets the task of the last background pass requested by <see cref="RequestFlush"/>. Used by tests.</summary>
    internal Task PendingFlush { get; private set; } = Task.CompletedTask;

    /// <summary>Starts listening to network and account changes and sends what is already queued (restart after a crash or an offline session).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
            return;

        _network.ConnectivityChanged += Network_ConnectivityChanged;
        _accountSubscription = _messenger.Subscribe<ScrobbleAccountStateChanged>(OnAccountStateChanged);

        RequestFlush();
    }

    /// <inheritdoc />
    public void RequestFlush()
    {
        if (Volatile.Read(ref _disposed) == 1)
            return;

        PendingFlush = Task.Run(() => FlushAsync(_cts.Token));
    }

    /// <summary>
    /// Runs a send pass for every service. Only one pass runs at a time: a call made during a pass makes the running
    /// pass go once more and returns at once. Never throws.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task completing when this call has nothing more to do.</returns>
    public async Task FlushAsync(CancellationToken ct)
    {
        Interlocked.Exchange(ref _requested, 1);

        while (Volatile.Read(ref _requested) == 1)
        {
            if (!await _gate.WaitAsync(0, CancellationToken.None))
                return;

            try
            {
                while (!ct.IsCancellationRequested && Interlocked.Exchange(ref _requested, 0) == 1)
                {
                    foreach (IScrobbleServiceClient client in _clients)
                        await FlushServiceAsync(client, ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Scrobbling: unexpected failure in the send pass");

                return;
            }
            finally
            {
                _gate.Release();
            }

            if (ct.IsCancellationRequested)
                return;
        }
    }

    private async Task FlushServiceAsync(IScrobbleServiceClient client, CancellationToken ct)
    {
        EScrobbleService service = client.Service;

        try
        {
            if (!_accounts.IsEnabled(service) || _accounts.GetState(service) != EScrobbleAccountState.Connected)
                return;

            if (IsBlocked(service) || !_network.IsConnected)
                return;

            while (!ct.IsCancellationRequested)
            {
                IReadOnlyList<QueuedScrobble> batch = await _queue.GetBatchAsync(service, client.MaxBatchSize, ct);

                if (batch.Count == 0)
                    return;

                List<QueuedScrobble> sendable = await DropStaleAsync(service, batch, ct);

                if (sendable.Count > 0)
                {
                    ScrobbleSubmitResult result = await client.SubmitAsync([.. sendable.Select(q => q.Entry)], ct);

                    if (result.IsAuthInvalid)
                    {
                        _accounts.MarkReconnectRequired(service);

                        return;
                    }

                    if (await ApplyResultAsync(service, sendable, result, ct))
                    {
                        ScheduleRetry(service, result.RetryAfter);

                        return;
                    }

                    _failures[service] = 0;
                }

                if (batch.Count < client.MaxBatchSize)
                    return;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Scrobbling: send pass to {Service} failed, will retry", service);
            ScheduleRetry(service, null);
        }
    }

    private async Task<List<QueuedScrobble>> DropStaleAsync(EScrobbleService service, IReadOnlyList<QueuedScrobble> batch, CancellationToken ct)
    {
        if (service != EScrobbleService.LastFm)
            return [.. batch];

        long limit = (_time.GetUtcNow() - LastFmMaxAge).ToUnixTimeSeconds();
        List<QueuedScrobble> stale = [.. batch.Where(q => q.Entry.StartedAtUnix < limit)];

        if (stale.Count == 0)
            return [.. batch];

        foreach (QueuedScrobble row in stale)
            _logger.LogWarning("Scrobbling: dropping {Artist} - {Title} for Last.fm, listened more than {Days} days ago", row.Entry.Artist, row.Entry.Title, LastFmMaxAge.Days);

        await _queue.DeleteAsync([.. stale.Select(q => q.Id)], ct);

        return [.. batch.Where(q => q.Entry.StartedAtUnix >= limit)];
    }

    private async Task<bool> ApplyResultAsync(EScrobbleService service, List<QueuedScrobble> sent, ScrobbleSubmitResult result, CancellationToken ct)
    {
        List<long> toDelete = [];
        List<QueuedScrobble> toRetry = [];

        for (int i = 0; i < sent.Count; i++)
        {
            ScrobbleItemResult item = i < result.Items.Count ? result.Items[i] : ScrobbleItemResult.Retry;

            switch (item.Outcome)
            {
                case EScrobbleOutcome.Accepted:
                    toDelete.Add(sent[i].Id);
                    break;

                case EScrobbleOutcome.Dropped:
                    _logger.LogWarning("Scrobbling: {Service} refused {Artist} - {Title} for good ({Reason}), dropped", service, sent[i].Entry.Artist, sent[i].Entry.Title, item.Reason);
                    toDelete.Add(sent[i].Id);
                    break;

                default:
                    toRetry.Add(sent[i]);
                    break;
            }
        }

        if (toRetry.Count > 0)
        {
            // A whole batch failing together points at the service (outage, 429, 5xx, missing key), not at the rows:
            // only a partial failure counts as an attempt, so a long outage never empties the queue.
            bool countAttempt = _network.IsConnected && toRetry.Count < sent.Count;
            List<long> abandoned = [];
            List<long> toIncrement = [];

            foreach (QueuedScrobble row in toRetry)
            {
                if (countAttempt && row.Attempts + 1 >= MaxAttempts)
                {
                    _logger.LogWarning("Scrobbling: {Service} kept failing for {Artist} - {Title} after {Attempts} attempts, dropped", service, row.Entry.Artist, row.Entry.Title, row.Attempts + 1);
                    abandoned.Add(row.Id);
                }
                else if (countAttempt)
                {
                    toIncrement.Add(row.Id);
                }
            }

            toDelete.AddRange(abandoned);

            if (toIncrement.Count > 0)
                await _queue.IncrementAttemptsAsync(toIncrement, ct);
        }

        if (toDelete.Count > 0)
            await _queue.DeleteAsync(toDelete, ct);

        return toRetry.Count > 0;
    }

    private bool IsBlocked(EScrobbleService service) =>
        _blockedUntil.TryGetValue(service, out DateTimeOffset until) && _time.GetUtcNow() < until;

    private void ScheduleRetry(EScrobbleService service, TimeSpan? retryAfter)
    {
        if (Volatile.Read(ref _disposed) == 1)
            return;

        int failures = _failures.AddOrUpdate(service, 1, (_, count) => Math.Min(count + 1, 32));
        TimeSpan delay = TimeSpan.FromTicks(Math.Min(MaxBackoff.Ticks, InitialBackoff.Ticks << Math.Min(failures - 1, 16)));

        if (retryAfter is { } asked && asked > delay)
            delay = asked;

        _blockedUntil[service] = _time.GetUtcNow() + delay;

        ITimer timer = _time.CreateTimer(_ => RequestFlush(), null, delay, Timeout.InfiniteTimeSpan);

        if (_timers.TryGetValue(service, out ITimer? previous))
            previous.Dispose();

        _timers[service] = timer;

        _logger.LogInformation("Scrobbling: next attempt for {Service} in {Delay}", service, delay);
    }

    private void Network_ConnectivityChanged(object? sender, bool isConnected)
    {
        if (!isConnected)
            return;

        _blockedUntil.Clear();
        _failures.Clear();
        RequestFlush();
    }

    private void OnAccountStateChanged(ScrobbleAccountStateChanged message)
    {
        if (message.State != EScrobbleAccountState.Connected)
            return;

        _blockedUntil.TryRemove(message.Service, out _);
        _failures.TryRemove(message.Service, out _);
        RequestFlush();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        _network.ConnectivityChanged -= Network_ConnectivityChanged;
        _accountSubscription?.Dispose();
        _cts.Cancel();

        foreach (ITimer timer in _timers.Values)
            timer.Dispose();

        _timers.Clear();
    }
}