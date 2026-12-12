using System.Threading.Channels;
using CleanArch.DevKit.Guards;
using Microsoft.Extensions.Logging;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Domain.Enums;

namespace Rok.Application.Features.Scrobbling;

/// <summary>
/// Turns player messages into scrobbles. The message handlers only note the current track and post a work item to a
/// bounded channel, so the player thread never waits on the database or the network. A background loop then sends the
/// "now playing" notifications and queues the finished listens, and never lets an exception escape.
/// </summary>
public sealed class ScrobbleCoordinator : IDisposable
{
    private const int ChannelCapacity = 64;
    private static readonly TimeSpan NowPlayingTimeout = TimeSpan.FromSeconds(15);

    private readonly IPlayerService _playerService;
    private readonly IScrobbleQueueRepository _queue;
    private readonly IReadOnlyList<IScrobbleServiceClient> _clients;
    private readonly ScrobbleAccountService _accounts;
    private readonly IScrobbleQueueFlusher _flusher;
    private readonly TimeProvider _time;
    private readonly ILogger<ScrobbleCoordinator> _logger;
    private readonly Channel<Work> _channel = Channel.CreateBounded<Work>(new BoundedChannelOptions(ChannelCapacity)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
    });

    private readonly CancellationTokenSource _cts = new();
    private readonly List<IDisposable> _subscriptions = [];
    private readonly Lock _stateLock = new();
    private CurrentTrack? _current;
    private readonly TaskCompletionSource _loopCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _started;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="ScrobbleCoordinator"/> class.</summary>
    /// <param name="messenger">Messenger the player publishes on.</param>
    /// <param name="playerService">Player, read for the playback state.</param>
    /// <param name="queue">Persistent queue.</param>
    /// <param name="clients">Service clients, one per service.</param>
    /// <param name="accounts">Account state.</param>
    /// <param name="flusher">Flusher woken when a listen is queued.</param>
    /// <param name="time">Time source.</param>
    /// <param name="logger">Logger.</param>
    public ScrobbleCoordinator(
        IMessenger messenger,
        IPlayerService playerService,
        IScrobbleQueueRepository queue,
        IEnumerable<IScrobbleServiceClient> clients,
        ScrobbleAccountService accounts,
        IScrobbleQueueFlusher flusher,
        TimeProvider time,
        ILogger<ScrobbleCoordinator> logger)
    {
        Guard.NotNull(messenger);
        _playerService = Guard.NotNull(playerService);
        _queue = Guard.NotNull(queue);
        _clients = [.. Guard.NotNull(clients)];
        _accounts = Guard.NotNull(accounts);
        _flusher = Guard.NotNull(flusher);
        _time = Guard.NotNull(time);
        _logger = Guard.NotNull(logger);

        _subscriptions.Add(messenger.Subscribe<MediaChangedMessage>(OnMediaChanged));
        _subscriptions.Add(messenger.Subscribe<MediaStateChanged>(OnMediaStateChanged));
    }

    /// <summary>Starts the background loop. Messages received before are buffered.</summary>
    public void Start()
    {
        lock (_stateLock)
        {
            if (_disposed || _started)
                return;

            _started = true;
            _ = Task.Run(RunAsync);
        }
    }

    /// <summary>Stops accepting messages and waits until the buffered work is processed. Used by tests.</summary>
    /// <returns>A task completing when the loop has drained.</returns>
    internal Task DrainAsync()
    {
        Start();
        _channel.Writer.TryComplete();

        return _loopCompleted.Task.WaitAsync(CancellationToken.None);
    }

    private void OnMediaChanged(MediaChangedMessage message)
    {
        try
        {
            Work? listen = null;
            Work? nowPlaying = null;

            lock (_stateLock)
            {
                CurrentTrack? previous = _current;

                if (previous is not null
                    && message.PreviousTrack is { } finished
                    && finished.Id == previous.Id
                    && message.DurationPlayed is { } played
                    && ScrobbleRule.IsEligible(finished.Duration, played))
                {
                    listen = new ListenWork(previous.Track, previous.StartedAtUnix);
                }

                _current = message.NewTrack is { } started && !message.QueueEnded && IsScrobbable(started)
                    ? new CurrentTrack(started.Id, ToScrobbleTrack(started), _time.GetUtcNow().ToUnixTimeSeconds())
                    : null;

                if (_current is not null && _playerService.PlaybackState == EPlaybackState.Playing)
                    nowPlaying = TakeNowPlaying();
            }

            Post(listen);
            Post(nowPlaying);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scrobbling: could not handle a track change");
        }
    }

    private void OnMediaStateChanged(MediaStateChanged message)
    {
        if (message.State != EPlaybackState.Playing)
            return;

        try
        {
            Work? nowPlaying;

            lock (_stateLock)
                nowPlaying = TakeNowPlaying();

            Post(nowPlaying);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scrobbling: could not handle a playback state change");
        }
    }

    private Work? TakeNowPlaying()
    {
        if (_current is null || _current.NowPlayingSent)
            return null;

        _current.NowPlayingSent = true;

        return new NowPlayingWork(_current.Track);
    }

    private void Post(Work? work)
    {
        if (work is not null)
            _channel.Writer.TryWrite(work);
    }

    private static bool IsScrobbable(TrackDto track) =>
        !string.IsNullOrWhiteSpace(track.ArtistName) && !string.IsNullOrWhiteSpace(track.Title);

    private static ScrobbleTrack ToScrobbleTrack(TrackDto track) => new(
        track.ArtistName,
        track.Title,
        string.IsNullOrWhiteSpace(track.AlbumName) ? null : track.AlbumName,
        null,
        track.TrackNumber,
        (int)Math.Min(track.Duration, int.MaxValue));

    private async Task RunAsync()
    {
        try
        {
            await ProcessAsync();
        }
        finally
        {
            _loopCompleted.TrySetResult();
        }
    }

    private async Task ProcessAsync()
    {
        try
        {
            await foreach (Work work in _channel.Reader.ReadAllAsync(_cts.Token))
            {
                try
                {
                    await HandleAsync(work, _cts.Token);
                }
                catch (OperationCanceledException) when (_cts.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Scrobbling: could not process a work item");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scrobbling: the background loop stopped");
        }
    }

    private async Task HandleAsync(Work work, CancellationToken ct)
    {
        bool queued = false;

        foreach (IScrobbleServiceClient client in _clients)
        {
            EScrobbleService service = client.Service;

            try
            {
                if (!_accounts.IsEnabled(service))
                    continue;

                EScrobbleAccountState state = _accounts.GetState(service);

                if (work is NowPlayingWork nowPlaying && state == EScrobbleAccountState.Connected)
                {
                    using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(NowPlayingTimeout);
                    await client.UpdateNowPlayingAsync(nowPlaying.Track, timeout.Token);
                }
                else if (work is ListenWork listen && state != EScrobbleAccountState.Disconnected)
                {
                    ScrobbleTrack track = listen.Track;
                    var entry = new ScrobbleEntry(service, track.Artist, track.Title, track.Album, track.AlbumArtist, track.TrackNumber, track.DurationSeconds, listen.StartedAtUnix);
                    queued |= await _queue.AddAsync(entry, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Scrobbling: {Service} work item failed", service);
            }
        }

        if (queued)
            _flusher.RequestFlush();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed)
                return;

            _disposed = true;
        }

        foreach (IDisposable subscription in _subscriptions)
            subscription.Dispose();

        _subscriptions.Clear();
        _channel.Writer.TryComplete();
        _cts.Cancel();
    }

    private abstract record Work;

    private sealed record NowPlayingWork(ScrobbleTrack Track) : Work;

    private sealed record ListenWork(ScrobbleTrack Track, long StartedAtUnix) : Work;

    private sealed class CurrentTrack(long id, ScrobbleTrack track, long startedAtUnix)
    {
        public long Id { get; } = id;

        public ScrobbleTrack Track { get; } = track;

        public long StartedAtUnix { get; } = startedAtUnix;

        public bool NowPlayingSent { get; set; }
    }
}