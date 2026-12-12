namespace Rok.ViewModels.Track.Services;

/// <summary>
/// Single subscriber of <see cref="TrackScoreUpdateMessage"/> for all track rows. Rows are indexed by track id
/// through weak references, so the registry never keeps a row alive.
/// </summary>
public sealed class TrackScoreRegistry : ITrackScoreRegistry, IDisposable
{
    private const int MinSweepThreshold = 4096;

    private readonly Lock _lock = new();
    private readonly Dictionary<long, List<WeakReference<ITrackScoreTarget>>> _index = [];
    private readonly IDisposable _subscription;
    private int _entryCount;
    private int _registrationsSinceSweep;
    private int _liveCountAfterLastSweep;

    public TrackScoreRegistry(IMessenger messenger)
    {
        _subscription = messenger.Subscribe<TrackScoreUpdateMessage>(OnScoreUpdated);
    }

    /// <inheritdoc />
    public int EntryCount
    {
        get
        {
            lock (_lock)
                return _entryCount;
        }
    }

    /// <inheritdoc />
    public void Register(long trackId, ITrackScoreTarget target)
    {
        if (trackId <= 0)
            return;

        lock (_lock)
        {
            if (!_index.TryGetValue(trackId, out List<WeakReference<ITrackScoreTarget>>? bucket))
            {
                bucket = [];
                _index[trackId] = bucket;
            }

            bucket.Add(new WeakReference<ITrackScoreTarget>(target));
            _entryCount++;
            _registrationsSinceSweep++;

            if (_registrationsSinceSweep >= Math.Max(MinSweepThreshold, _liveCountAfterLastSweep))
                Sweep();
        }
    }

    /// <inheritdoc />
    public void Unregister(long trackId, ITrackScoreTarget target)
    {
        lock (_lock)
        {
            if (!_index.TryGetValue(trackId, out List<WeakReference<ITrackScoreTarget>>? bucket))
                return;

            _entryCount -= bucket.RemoveAll(reference => !reference.TryGetTarget(out ITrackScoreTarget? current) || ReferenceEquals(current, target));

            if (bucket.Count == 0)
                _index.Remove(trackId);
        }
    }

    public void Dispose()
    {
        _subscription.Dispose();
    }

    private void OnScoreUpdated(TrackScoreUpdateMessage message)
    {
        List<ITrackScoreTarget> targets = [];

        lock (_lock)
        {
            if (!_index.TryGetValue(message.TrackId, out List<WeakReference<ITrackScoreTarget>>? bucket))
                return;

            _entryCount -= bucket.RemoveAll(reference =>
            {
                if (reference.TryGetTarget(out ITrackScoreTarget? target))
                {
                    targets.Add(target);

                    return false;
                }

                return true;
            });

            if (bucket.Count == 0)
                _index.Remove(message.TrackId);
        }

        foreach (ITrackScoreTarget target in targets)
            target.ApplyScore(message.Score);
    }

    private void Sweep()
    {
        List<long>? emptied = null;
        int live = 0;

        foreach (KeyValuePair<long, List<WeakReference<ITrackScoreTarget>>> entry in _index)
        {
            _entryCount -= entry.Value.RemoveAll(reference => !reference.TryGetTarget(out _));
            live += entry.Value.Count;

            if (entry.Value.Count == 0)
                (emptied ??= []).Add(entry.Key);
        }

        if (emptied is not null)
        {
            foreach (long id in emptied)
                _index.Remove(id);
        }

        _liveCountAfterLastSweep = live;
        _registrationsSinceSweep = 0;
    }
}