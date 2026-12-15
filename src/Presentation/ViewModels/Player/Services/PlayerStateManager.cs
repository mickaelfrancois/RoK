using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Rok.Application.Dto.Lyrics;
using Rok.Application.Player;
using Rok.ViewModels.Album;
using Rok.ViewModels.Artist;
using Rok.ViewModels.Track;

namespace Rok.ViewModels.Player.Services;

public partial class PlayerStateManager : ObservableObject
{
    private readonly DispatcherQueue _dispatcherQueue;

    private TrackViewModel? _currentTrack;
    public TrackViewModel? CurrentTrack
    {
        get => _currentTrack;
        set
        {
            _currentTrack = value;
            OnPropertyChanged();
        }
    }

    private ArtistViewModel? _currentArtist;
    public ArtistViewModel? CurrentArtist
    {
        get => _currentArtist;
        set
        {
            _currentArtist = value;
            OnPropertyChanged();
        }
    }

    private AlbumViewModel? _currentAlbum;
    public AlbumViewModel? CurrentAlbum
    {
        get => _currentAlbum;
        set
        {
            _currentAlbum = value;
            OnPropertyChanged();
        }
    }

    private bool _canSkipNext;
    public bool CanSkipNext
    {
        get => _canSkipNext;
        set
        {
            if (_canSkipNext != value)
            {
                _canSkipNext = value;
                OnPropertyChanged();
            }
        }
    }

    private bool _canSkipPrevious;
    public bool CanSkipPrevious
    {
        get => _canSkipPrevious;
        set
        {
            if (_canSkipPrevious != value)
            {
                _canSkipPrevious = value;
                OnPropertyChanged();
            }
        }
    }

    private EPlaybackState _playbackState = EPlaybackState.Stopped;
    public EPlaybackState PlaybackState
    {
        get => _playbackState;
        set
        {
            _playbackState = value;
            OnPropertyChanged();
        }
    }

    private LyricsModel? _lyrics = new();
    public LyricsModel? Lyrics => _lyrics;

    private int _lyricsCurrentIndex = 0;

    public int CurrentLyricIndex => _lyricsCurrentIndex;

    public bool LyricsExist { get; set; } = false;

    public SyncLyricsModel SyncLyrics { get; set; } = new();

    private LyricLine _currentLyric = new();
    public LyricLine CurrentLyric
    {
        get => _currentLyric;
        set
        {
            _currentLyric = value;
            OnPropertyChanged();
        }
    }

    private string _previousLyric = string.Empty;
    public string PreviousLyric
    {
        get => _previousLyric;
        set
        {
            _previousLyric = value;
            OnPropertyChanged();
        }
    }

    private string _nextLyric = string.Empty;
    public string NextLyric
    {
        get => _nextLyric;
        set
        {
            _nextLyric = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<LyricLine> LyricsLines => SyncLyrics.Lyrics;

    public bool IsSynchronizedLyrics => _lyrics?.LyricsType == ELyricsType.Synchronized;

    public string? PlainLyrics => _lyrics?.PlainLyrics;


    public PlayerStateManager(DispatcherQueue dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
    }

    public void SetLyrics(LyricsModel? lyrics)
    {
        _lyrics = lyrics;
        OnPropertyChanged(nameof(Lyrics));
        OnPropertyChanged(nameof(LyricsExist));
        OnPropertyChanged(nameof(IsSynchronizedLyrics));
        OnPropertyChanged(nameof(PlainLyrics));
    }

    public void SetSyncLyrics(SyncLyricsModel syncLyrics)
    {
        SyncLyrics = syncLyrics;
        OnPropertyChanged(nameof(LyricsLines));
    }

    public void ResetLyrics()
    {
        _lyrics = new();
        LyricsExist = false;
        SyncLyrics = new();
        SyncLyrics.Lyrics.Clear();
        _lyricsCurrentIndex = -1;
        CurrentLyric = new();
        PreviousLyric = string.Empty;
        NextLyric = string.Empty;

        OnPropertyChanged(nameof(CurrentLyric));
        OnPropertyChanged(nameof(CurrentLyricIndex));
        OnPropertyChanged(nameof(LyricsLines));
        OnPropertyChanged(nameof(LyricsExist));
    }

    public void UpdateLyricsTime(TimeSpan time)
    {
        if (SyncLyrics == null)
            return;

        int previousIndex = _lyricsCurrentIndex;

        bool seekingBackward = _lyricsCurrentIndex >= 0
            && _lyricsCurrentIndex < SyncLyrics.Time.Count
            && time < SyncLyrics.Time[_lyricsCurrentIndex];

        if (seekingBackward)
            _lyricsCurrentIndex = -1;

        int start = _lyricsCurrentIndex + 1;

        for (int i = start; i < SyncLyrics.Time.Count; i++)
        {
            if (SyncLyrics.Time[i] > time)
            {
                _lyricsCurrentIndex = i - 1;
                break;
            }

            if (i == SyncLyrics.Time.Count - 1)
                _lyricsCurrentIndex = i;
        }

        if (_lyricsCurrentIndex != previousIndex)
            OnPropertyChanged(nameof(CurrentLyricIndex));

        if (_lyricsCurrentIndex < 0 || _lyricsCurrentIndex >= LyricsLines.Count)
        {
            PreviousLyric = string.Empty;
            CurrentLyric = new();
            NextLyric = _lyricsCurrentIndex < 0 && LyricsLines.Count > 0 ? LyricsLines[0].Lyric : string.Empty;
        }
        else
        {
            PreviousLyric = _lyricsCurrentIndex - 1 >= 0 ? LyricsLines[_lyricsCurrentIndex - 1].Lyric : string.Empty;
            CurrentLyric = LyricsLines[_lyricsCurrentIndex];
            NextLyric = _lyricsCurrentIndex + 1 < LyricsLines.Count ? LyricsLines[_lyricsCurrentIndex + 1].Lyric : string.Empty;
        }
    }

    /// <summary>
    /// Queues a synchronous callback on the UI thread.
    /// </summary>
    /// <remarks>
    /// Never pass an <c>async</c> lambda here: it binds as <c>async void</c> and any fault crashes
    /// the process. Use the <see cref="ExecuteOnUIThread(Func{Task}, Action{Exception})"/> overload.
    /// </remarks>
    public void ExecuteOnUIThread(Action action)
    {
        _dispatcherQueue.TryEnqueue(() => action());
    }

    /// <summary>
    /// Queues an asynchronous callback on the UI thread. The callback runs detached, so a fault
    /// reaching the dispatcher would tear the process down instead of failing the operation it
    /// belongs to: every exception is routed to <paramref name="onError"/> instead.
    /// </summary>
    public void ExecuteOnUIThread(Func<Task> action, Action<Exception> onError)
    {
        _dispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                onError(exception);
            }
        });
    }
}