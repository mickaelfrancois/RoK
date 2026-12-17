using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Dto.Lyrics;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Application.Player.Output;
using Rok.Services;
using Rok.Services.Accessibility;
using Rok.ViewModels.Album;
using Rok.ViewModels.Artist;
using Rok.ViewModels.Listening.Services;
using Rok.ViewModels.Player.Services;
using Rok.ViewModels.Radio.Services;
using Rok.ViewModels.Track;

namespace Rok.ViewModels.Player;

public partial class PlayerViewModel : ObservableObject, IDisposable
{
    private readonly IPlayerService _player;
    private readonly ResourceLoader _resourceLoader;
    private readonly IMediator _mediator;
    private readonly NavigationService _navigationService;
    private readonly IPlayerSleepModeService _playerSleepModeService;
    private readonly ILogger<PlayerViewModel> _logger;
    private readonly ITelemetryClient _telemetryClient;
    private bool _disposed;
    private int _mediaChangeGeneration;

    private readonly PlayerDataLoader _dataLoader;
    private readonly PlayerLyricsService _lyricsService;
    private readonly PlayerListenTracker _listenTracker;
    private readonly PlayerTimerManager _timerManager;
    private readonly PlayerStateManager _stateManager;
    private readonly RadioPictureService _radioPictureService;
    private readonly IMessenger _messenger;
    private readonly List<IDisposable> _subscriptions = new();
    private readonly VolumeWheelAccumulator _volumeWheel = new();

    private readonly FullScreenState _fullScreenState;
    private readonly IEqualizerWindowService _equalizerWindowService;

    public TrackViewModel? CurrentTrack => _stateManager.CurrentTrack;
    public ArtistViewModel? CurrentArtist => _stateManager.CurrentArtist;
    public AlbumViewModel? CurrentAlbum => _stateManager.CurrentAlbum;

    /// <summary>
    /// Background tint of the player bar; alpha 0 means "keep the default brand color".
    /// </summary>
    public Windows.UI.Color BarTintColor => PlayerBarTint.Resolve(Mode, CurrentAlbum?.DominantColor ?? default);
    public bool CanSkipNext
    {
        get => _stateManager.CanSkipNext;
        set => _stateManager.CanSkipNext = value;
    }
    public bool CanSkipPrevious
    {
        get => _stateManager.CanSkipPrevious;
        set => _stateManager.CanSkipPrevious = value;
    }
    public EPlaybackState PlaybackState
    {
        get => _stateManager.PlaybackState;
        set => _stateManager.PlaybackState = value;
    }

    [ObservableProperty]
    public partial EPlaybackMode Mode { get; set; }

    [ObservableProperty]
    public partial string? CurrentStationName { get; set; }

    [ObservableProperty]
    public partial BitmapImage? CurrentStationImage { get; set; }

    [ObservableProperty]
    public partial string? CurrentStreamTitle { get; set; }

    [ObservableProperty]
    public partial bool IsBuffering { get; set; }

    /// <summary>Exclusive output was requested but the current track plays shared.</summary>
    [ObservableProperty]
    public partial bool IsOutputFallback { get; set; }

    [ObservableProperty]
    public partial string? OutputFallbackToolTip { get; set; }

    /// <summary>Number of tracks queued after the current one. 0 in radio mode.</summary>
    [ObservableProperty]
    public partial int UpcomingCount { get; set; }

    [ObservableProperty]
    public partial bool HasUpcoming { get; set; }

    public bool IsMusicMode => Mode == EPlaybackMode.Music;
    public bool IsRadioMode => Mode == EPlaybackMode.Radio;

    public bool IsSleepModeActive => _playerSleepModeService.IsSleepTimerActive;
    public int RemainingSleepTime => _playerSleepModeService.GetRemainingSleepTimeInSeconds();
    public string SleepMenuLabel => ListeningHeaderLabels.SleepButton(
        IsSleepModeActive,
        RemainingSleepTime,
        _resourceLoader.GetString("listeningSleepIdle"),
        _resourceLoader.GetString("listeningSleepRemaining"));

    public string SleepTimerBadgeText => SleepTimerBadgeFormatter.Format(
        IsSleepModeActive,
        RemainingSleepTime,
        _resourceLoader.GetString("playerSleepBadgeMinutes"),
        _resourceLoader.GetString("playerSleepBadgeSeconds"));

    /// <summary>Gets or sets whether the user opened the lyrics side panel. Kept in memory only.</summary>
    [ObservableProperty]
    public partial bool IsLyricsPanelOpen { get; set; }

    /// <summary>Gets whether the lyrics button of the playback bar is visible.</summary>
    public bool IsLyricsButtonVisible => PlayerBarVisibility.IsLyricsButtonVisible(Mode, LyricsExist);

    /// <summary>Gets whether the lyrics side panel is displayed.</summary>
    public bool IsLyricsPanelVisible => PlayerBarVisibility.IsLyricsPanelVisible(IsLyricsPanelOpen, Mode, LyricsExist);

    [RelayCommand]
    private void ToggleLyricsPanel() => IsLyricsPanelOpen = !IsLyricsPanelOpen;

    [RelayCommand]
    private void CloseLyricsPanel() => IsLyricsPanelOpen = false;

    private void NotifyLyricsAvailabilityChanged()
    {
        OnPropertyChanged(nameof(IsLyricsButtonVisible));
        OnPropertyChanged(nameof(IsLyricsPanelVisible));
    }

    partial void OnIsLyricsPanelOpenChanged(bool value) => NotifyLyricsAvailabilityChanged();

    public ERepeatMode RepeatMode => _player.RepeatMode;

    public bool IsRepeatActive => _player.RepeatMode != ERepeatMode.Off;

    public bool IsRepeatOne => _player.RepeatMode == ERepeatMode.One;

    [RelayCommand]
    private void CycleRepeatMode()
    {
        _player.RepeatMode = RepeatModeCycle.Next(_player.RepeatMode);

        NotifyRepeatModeChanged();
    }

    public bool IsShuffleEnabled => _player.IsShuffleEnabled;

    public string RepeatLabel => _resourceLoader.GetString(PlayerModeTextKeys.Repeat(_player.RepeatMode));

    public string RepeatToolTip => KeyboardShortcutFormatter.WithShortcut(RepeatLabel, ShortcutId.Repeat);

    public string ShuffleLabel => _resourceLoader.GetString(PlayerModeTextKeys.Shuffle(_player.IsShuffleEnabled));

    public string ShuffleToolTip => KeyboardShortcutFormatter.WithShortcut(ShuffleLabel, ShortcutId.Shuffle);

    public PlayerCommandTexts CommandTexts { get; }

    public string PlayPauseLabel => PlayerCommandTexts.PlayPauseLabel(PlaybackState, _resourceLoader.GetString);

    public string PlayPauseToolTip => PlayerCommandTexts.PlayPauseToolTip(PlaybackState, _resourceLoader.GetString);

    [RelayCommand]
    private void ToggleShuffle()
    {
        _player.IsShuffleEnabled = !_player.IsShuffleEnabled;

        NotifyShuffleModeChanged();
    }

    private void NotifyRepeatModeChanged()
    {
        OnPropertyChanged(nameof(RepeatMode));
        OnPropertyChanged(nameof(IsRepeatActive));
        OnPropertyChanged(nameof(IsRepeatOne));
        OnPropertyChanged(nameof(RepeatLabel));
        OnPropertyChanged(nameof(RepeatToolTip));
    }

    private void NotifyShuffleModeChanged()
    {
        OnPropertyChanged(nameof(IsShuffleEnabled));
        OnPropertyChanged(nameof(ShuffleLabel));
        OnPropertyChanged(nameof(ShuffleToolTip));
    }

    private void OnRepeatModeChanged(RepeatModeChanged message)
    {
        _stateManager.ExecuteOnUIThread(() =>
        {
            NotifyRepeatModeChanged();

            CanSkipNext = _player.CanNext;
            CanSkipPrevious = _player.CanPrevious;
        });
    }

    private void OnShuffleModeChanged(ShuffleModeChanged message)
    {
        _stateManager.ExecuteOnUIThread(NotifyShuffleModeChanged);
    }

    public TimeSpan DurationTotal
    {
        get
        {
            if (CurrentTrack == null)
                return new TimeSpan(0);

            return TimeSpan.FromSeconds(CurrentTrack.Track.Duration);
        }
    }

    public string DurationTotalStr => PlaybackTimeFormatter.Format(DurationTotal, DurationTotal);

    public TimeSpan ListenDuration => TimeSpan.FromSeconds(_player.Position);

    public string ListenDurationStr => PlaybackTimeFormatter.Format(ListenDuration, DurationTotal);

    public int Progression
    {
        get
        {
            const double epsilon = 1e-6;
            if (Math.Abs(DurationTotal.TotalSeconds) < epsilon)
                return 0;

            int position = (int)(ListenDuration.TotalSeconds * 100 / DurationTotal.TotalSeconds);

            if (position > 100)
                position = 100;

            if (position < 0)
                position = 1;

            return position;
        }
    }

    public double Volume
    {
        get => _player.Volume;
        set
        {
            if (value < 0)
                value = 0;
            if (value > 100)
                value = 100;

            _player.Volume = (float)value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsMuted));
            OnPropertyChanged(nameof(VolumeToolTip));
        }
    }

    public bool IsMuted
    {
        get => _player.IsMuted;
        set
        {
            _player.IsMuted = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Volume));
            OnPropertyChanged(nameof(VolumeToolTip));
        }
    }

    /// <summary>Gets the localized tooltip showing the current volume as a percentage.</summary>
    public string VolumeToolTip => string.Format(CultureInfo.CurrentCulture, _resourceLoader.GetString("playerVolumePercentToolTip"), VolumeWheelAccumulator.ToPercent(Volume));

    /// <summary>Applies a mouse wheel delta (120 per notch) to the volume.</summary>
    /// <param name="wheelDelta">The raw wheel delta reported by the pointer.</param>
    public void ApplyWheelDelta(int wheelDelta)
    {
        Volume = _volumeWheel.Apply(Volume, wheelDelta);
    }

    private void NotifyVolumeChanged()
    {
        OnPropertyChanged(nameof(Volume));
        OnPropertyChanged(nameof(IsMuted));
        OnPropertyChanged(nameof(VolumeToolTip));
    }

    private void OnVolumeChanged(VolumeChanged message)
    {
        _stateManager.ExecuteOnUIThread(NotifyVolumeChanged);
    }

    private bool IsPlaying => _player.PlaybackState == EPlaybackState.Playing;

    public EqualizerViewModel EqualizerViewModel { get; }

    public bool IsFullScreen => _fullScreenState.IsFullScreen;

    // Lyrics
    public bool LyricsExist => _stateManager.LyricsExist;
    public ObservableCollection<LyricLine> LyricsLines => _stateManager.LyricsLines;
    public LyricLine CurrentLyric => _stateManager.CurrentLyric;
    public string PreviousLyric => _stateManager.PreviousLyric;
    public string NextLyric => _stateManager.NextLyric;
    public bool IsSynchronizedLyrics => _stateManager.IsSynchronizedLyrics;
    public string? PlainLyrics => _stateManager.PlainLyrics;
    public int CurrentLyricIndex => _stateManager.CurrentLyricIndex;

    public PlayerViewModel(
        IPlayerService player,
        NavigationService navigationService,
        IMediator mediator,
        IMessenger messenger,
        PlayerDataLoader dataLoader,
        PlayerLyricsService lyricsService,
        PlayerListenTracker listenTracker,
        PlayerTimerManager timerManager,
        PlayerStateManager stateManager,
        EqualizerViewModel equalizerViewModel,
        IEqualizerWindowService equalizerWindowService,
        ResourceLoader resourceLoader,
        IPlayerSleepModeService playerSleepModeService,
        ITelemetryClient telemetryClient,
        RadioPictureService radioPictureService,
        ILogger<PlayerViewModel> logger)
    {
        _player = Guard.NotNull(player);
        _navigationService = Guard.NotNull(navigationService);
        _mediator = Guard.NotNull(mediator);
        _messenger = Guard.NotNull(messenger);
        _fullScreenState = new FullScreenState(_messenger);
        _dataLoader = Guard.NotNull(dataLoader);
        _lyricsService = Guard.NotNull(lyricsService);
        _listenTracker = Guard.NotNull(listenTracker);
        _timerManager = Guard.NotNull(timerManager);
        _stateManager = Guard.NotNull(stateManager);
        EqualizerViewModel = Guard.NotNull(equalizerViewModel);
        _equalizerWindowService = Guard.NotNull(equalizerWindowService);
        _resourceLoader = Guard.NotNull(resourceLoader);
        CommandTexts = PlayerCommandTexts.Create(_resourceLoader.GetString);
        _playerSleepModeService = Guard.NotNull(playerSleepModeService);
        _telemetryClient = Guard.NotNull(telemetryClient);
        _radioPictureService = Guard.NotNull(radioPictureService);
        _logger = Guard.NotNull(logger);

        _stateManager.PropertyChanged += OnStateManagerPropertyChanged;
        _playerSleepModeService.SleepTimerStateChanged += OnSleepTimerStateChanged;

        SubscribeToMessages();
        SubscribeToTimers();

        _timerManager.Start();
    }

    private void OnStateManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName))
            return;

        OnPropertyChanged(e.PropertyName);

        if (e.PropertyName == nameof(LyricsExist))
            NotifyLyricsAvailabilityChanged();

        if (e.PropertyName == nameof(PlaybackState))
        {
            OnPropertyChanged(nameof(PlayPauseLabel));
            OnPropertyChanged(nameof(PlayPauseToolTip));
        }
    }

    private void OnSleepTimerStateChanged(object? sender, bool isActive)
    {
        _stateManager.ExecuteOnUIThread(() =>
        {
            OnPropertyChanged(nameof(IsSleepModeActive));
            RefreshSleepTime();
        });
    }

    private void SubscribeToMessages()
    {
        _subscriptions.Add(_messenger.Subscribe<MediaChangedMessage>(message => _ = HandleMediaChangedAsync(message)));
        _subscriptions.Add(_messenger.Subscribe<MediaStateChanged>(OnMediaStateChanged));
        _subscriptions.Add(_messenger.Subscribe<MediaEndedEvent>(OnMediaEnded));
        _subscriptions.Add(_messenger.Subscribe<MediaAboutToEndEvent>(OnMediaAboutToEnd));
        _subscriptions.Add(_messenger.Subscribe<TrackScoreUpdateMessage>(OnTrackScoreUpdated));
        _subscriptions.Add(_messenger.Subscribe<PlaylistChanged>(OnPlaylistChanged));
        _subscriptions.Add(_messenger.Subscribe<RepeatModeChanged>(OnRepeatModeChanged));
        _subscriptions.Add(_messenger.Subscribe<ShuffleModeChanged>(OnShuffleModeChanged));
        _subscriptions.Add(_messenger.Subscribe<VolumeChanged>(OnVolumeChanged));
        _subscriptions.Add(_messenger.Subscribe<RadioStationChanged>(OnRadioStationChanged));
        _subscriptions.Add(_messenger.Subscribe<RadioMetadataChanged>(OnRadioMetadataChanged));
        _subscriptions.Add(_messenger.Subscribe<BufferingChanged>(OnBufferingChanged));
        _subscriptions.Add(_messenger.Subscribe<AudioOutputStateChanged>(OnAudioOutputStateChanged));
        _subscriptions.Add(_messenger.Subscribe<CompactModeMessage>(_ => OnCompactModeToggled()));
        _subscriptions.Add(_messenger.Subscribe<TitleCasingChanged>(_ => _stateManager.ExecuteOnUIThread(() => CurrentTrack?.RefreshDisplayCasing())));
    }

    private void OnCompactModeToggled()
    {
        // The compact-mode toggle Collapses/Restores MainGrid which contains
        // the PlayerView. WinUI x:Bind bindings that target null-propagating
        // paths (e.g. ViewModel.CurrentTrack.Title) sometimes fall through to
        // the parent DataContext after the visibility flip, displaying the
        // ViewModel's ToString() instead of the underlying value. Re-raising
        // the mode-driven flags forces every dependent binding to refresh.
        _stateManager.ExecuteOnUIThread(() =>
        {
            OnPropertyChanged(nameof(Mode));
            OnPropertyChanged(nameof(BarTintColor));
            OnPropertyChanged(nameof(IsMusicMode));
            OnPropertyChanged(nameof(IsRadioMode));
            OnPropertyChanged(nameof(CurrentStationName));
            OnPropertyChanged(nameof(CurrentStationImage));
            OnPropertyChanged(nameof(CurrentStreamTitle));
            OnPropertyChanged(nameof(CurrentTrack));
            NotifyLyricsAvailabilityChanged();
        });
    }

    partial void OnModeChanged(EPlaybackMode value)
    {
        OnPropertyChanged(nameof(BarTintColor));
        OnPropertyChanged(nameof(IsMusicMode));
        OnPropertyChanged(nameof(IsRadioMode));
        NotifyLyricsAvailabilityChanged();
    }

    private void OnRadioStationChanged(RadioStationChanged message)
    {
        _stateManager.ExecuteOnUIThread(() =>
        {
            CurrentStationName = message.Station.Name;
            CurrentStationImage = _radioPictureService.LoadPicture(message.Station.Id);
            CurrentStreamTitle = null;
            Mode = EPlaybackMode.Radio;
            CanSkipNext = false;
            CanSkipPrevious = false;
            RefreshUpcomingCount();
        });
    }

    private void OnRadioMetadataChanged(RadioMetadataChanged message)
    {
        _stateManager.ExecuteOnUIThread(() =>
        {
            CurrentStreamTitle = message.StreamTitle;
        });
    }

    private void OnBufferingChanged(BufferingChanged message)
    {
        _stateManager.ExecuteOnUIThread(() =>
        {
            IsBuffering = message.IsBuffering;
        });
    }

    private void OnAudioOutputStateChanged(AudioOutputStateChanged message)
    {
        EExclusiveFallbackReason? reason = message.State.IsOpen && !message.IsLive ? message.State.FallbackReason : null;

        _stateManager.ExecuteOnUIThread(() =>
        {
            IsOutputFallback = reason is not null;
            OutputFallbackToolTip = reason is null ? null : _resourceLoader.GetString(AudioOutputTextKeys.FallbackToolTip(reason.Value));
        });
    }

    private void SubscribeToTimers()
    {
        _timerManager.UpdateTick += OnUpdateTimerTick;
        _timerManager.LyricTick += OnLyricTimerTick;
        _timerManager.BackdropTick += OnBackdropTimerTick;
    }

    public void SetPosition(double position)
    {
        if (_player.CanSeek)
        {
            _player.Position = position;

            OnPropertyChanged(nameof(ListenDuration));
            OnPropertyChanged(nameof(ListenDurationStr));
            OnPropertyChanged(nameof(Progression));

            if (CurrentTrack != null)
                _stateManager.UpdateLyricsTime(ListenDuration);
        }
    }

    private void OnBackdropTimerTick(object? sender, EventArgs e)
    {
        if (CurrentTrack != null)
            OnPropertyChanged(nameof(CurrentArtist));
    }

    public void RefreshSleepTime()
    {
        OnPropertyChanged(nameof(RemainingSleepTime));
        OnPropertyChanged(nameof(SleepMenuLabel));
        OnPropertyChanged(nameof(SleepTimerBadgeText));
    }

    private void OnUpdateTimerTick(object? sender, EventArgs e)
    {
        if (IsSleepModeActive)
            RefreshSleepTime();

        if (IsPlaying)
        {
            CanSkipPrevious = _player.CanPrevious;

            OnPropertyChanged(nameof(Progression));
            OnPropertyChanged(nameof(DurationTotal));
            OnPropertyChanged(nameof(DurationTotalStr));
            OnPropertyChanged(nameof(ListenDuration));
            OnPropertyChanged(nameof(ListenDurationStr));
        }
    }

    private void OnLyricTimerTick(object? sender, EventArgs e)
    {
        if (CurrentTrack != null && IsPlaying)
        {
            _stateManager.UpdateLyricsTime(ListenDuration);
        }
    }

    private void OnTrackScoreUpdated(TrackScoreUpdateMessage message)
    {
        _logger.LogDebug("Player VM handle track score updated");

        foreach (TrackDto track in _player.Playlist.Where(c => c.Id == message.TrackId))
            track.Score = message.Score;

        OnPropertyChanged(string.Empty);
    }

    private void OnMediaAboutToEnd(MediaAboutToEndEvent message)
    {
        _logger.LogDebug("Player VM handle media about to end: title {Title}", message.Track.Title);
    }

    private void OnMediaEnded(MediaEndedEvent message)
    {
        _logger.LogDebug("Player VM handle media end");

        _stateManager.ExecuteOnUIThread(() =>
        {
            message.Track.Listening = false;
        });
    }

    private async Task HandleMediaChangedAsync(MediaChangedMessage message)
    {
        try
        {
            await OnMediaChangedAsync(message);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Player VM failed to handle media changed: {Message}.", exception.Message);
        }
    }

    private bool IsLatestMediaChange(int generation) => Volatile.Read(ref _mediaChangeGeneration) == generation;

    private async Task OnMediaChangedAsync(MediaChangedMessage message)
    {
        if (message.QueueEnded)
        {
            _stateManager.ExecuteOnUIThread(() => RecordPreviousListenAsync(message),
                exception => _logger.LogError(exception, "Player VM failed to record the last listen of the queue: {Message}.", exception.Message));

            return;
        }

        int generation = Interlocked.Increment(ref _mediaChangeGeneration);
        TrackDto? newTrack = message.NewTrack;

        _logger.LogDebug("Player VM handle media changed: title {Title}.", newTrack?.Title);

        TrackViewModel? trackViewModel = null;
        AlbumViewModel? albumViewModel = null;
        ArtistViewModel? artistViewModel = null;

        if (newTrack != null)
        {
            await _telemetryClient.CaptureEventAsync("Player", "TrackChanged");

            trackViewModel = _dataLoader.CreateTrackViewModel(newTrack);

            if (newTrack.AlbumId.HasValue && IsLatestMediaChange(generation))
                albumViewModel = await _dataLoader.GetAlbumByIdAsync(newTrack.AlbumId.Value);

            if (newTrack.ArtistId.HasValue && IsLatestMediaChange(generation))
                artistViewModel = await _dataLoader.GetArtistByIdAsync(newTrack.ArtistId.Value);
        }

        _stateManager.ExecuteOnUIThread(async () =>
        {
            await RecordPreviousListenAsync(message);

            if (!IsLatestMediaChange(generation))
                return;

            TrackViewModel? previousTrack = CurrentTrack;
            ArtistViewModel? previousArtist = CurrentArtist;

            CanSkipNext = _player.CanNext;
            CanSkipPrevious = _player.CanPrevious;
            RefreshUpcomingCount();

            if (previousTrack != null)
            {
                previousTrack.Listening = false;
                previousTrack.Listened = true;
            }

            _stateManager.ResetLyrics();

            if (newTrack != null && trackViewModel != null)
            {
                albumViewModel?.LoadPicture();

                _stateManager.CurrentTrack = trackViewModel;
                _stateManager.CurrentAlbum = albumViewModel;
                _stateManager.CurrentArtist = artistViewModel;
                OnPropertyChanged(nameof(BarTintColor));

                await UpdateListenCountAsync();

                if (!IsLatestMediaChange(generation))
                    return;

                trackViewModel.Listening = true;

                await LoadLyricsAsync();

                if (!IsLatestMediaChange(generation))
                    return;

                await EqualizerViewModel.ApplyPresetAsync(newTrack);

                if (!IsLatestMediaChange(generation))
                    return;

                if (CurrentArtist != null && CurrentArtist != previousArtist)
                    LoadBackdrop();
            }
            else
            {
                _logger.LogDebug("Media changed to nothing.");

                _stateManager.CurrentTrack = null;
                _stateManager.CurrentArtist = null;
                _stateManager.CurrentAlbum = null;
            }

            OnPropertyChanged(string.Empty);
        },
        exception => _logger.LogError(exception, "Player VM failed to handle media changed: {Message}.", exception.Message));
    }

    private Task RecordPreviousListenAsync(MediaChangedMessage message)
    {
        TrackDto? previousTrack = message.PreviousTrack;

        if (previousTrack == null)
            return Task.CompletedTask;

        return _listenTracker.UpdateListeningEventsAsync(previousTrack.Id,
            previousTrack.ArtistId,
            previousTrack.AlbumId,
            previousTrack.GenreId,
            message.DurationPlayed ?? 0,
            previousTrack.Duration);
    }

    private void OnMediaStateChanged(MediaStateChanged message)
    {
        _logger.LogDebug("Player VM handle media state changed: {State}.", message.State);

        _stateManager.ExecuteOnUIThread(() =>
        {
            PlaybackState = message.State;
            CanSkipNext = _player.CanNext;
            CanSkipPrevious = _player.CanPrevious;

            if (_player.Mode != EPlaybackMode.Radio)
                Mode = _player.Mode;

            RefreshUpcomingCount();
        });
    }

    private void OnPlaylistChanged(PlaylistChanged message)
    {
        _listenTracker.ClearCache();

        _stateManager.ExecuteOnUIThread(RefreshUpcomingCount);
    }

    private void RefreshUpcomingCount()
    {
        UpcomingCount = _player.Mode == EPlaybackMode.Radio ? 0 : _player.UpcomingCount;
        HasUpcoming = UpcomingCount > 0;
    }

    private void LoadBackdrop()
    {
        _timerManager.StopBackdropTimer();
        CurrentArtist?.LoadBackdrop();
        _timerManager.StartBackdropTimer();
    }

    private async Task UpdateListenCountAsync()
    {
        if (CurrentTrack == null)
            return;

        await _listenTracker.UpdateTrackListenAsync(CurrentTrack.Track.Id);

        if (CurrentTrack.Track.GenreId.HasValue)
            await _listenTracker.UpdateGenreListenAsync(CurrentTrack.Track.GenreId.Value);

        if (CurrentTrack.Track.AlbumId.HasValue)
            await _listenTracker.UpdateAlbumListenAsync(CurrentTrack.Track.AlbumId.Value);

        if (CurrentTrack.Track.ArtistId.HasValue)
            await _listenTracker.UpdateArtistListenAsync(CurrentTrack.Track.ArtistId.Value);
    }

    private async Task LoadLyricsAsync()
    {
        if (CurrentTrack == null)
            return;

        _stateManager.LyricsExist = _lyricsService.CheckLyricsExists(CurrentTrack.Track.MusicFile);

        if (_stateManager.LyricsExist)
        {
            LyricsModel? lyrics = await _lyricsService.LoadLyricsAsync(CurrentTrack.Track.MusicFile);
            _stateManager.SetLyrics(lyrics);

            if (lyrics != null && lyrics.LyricsType == ELyricsType.Synchronized && !string.IsNullOrEmpty(lyrics.SynchronizedLyrics))
            {
                SyncLyricsModel syncLyrics = _lyricsService.ParseSynchronizedLyrics(lyrics.SynchronizedLyrics);
                _stateManager.SetSyncLyrics(syncLyrics);
            }
        }

        OnPropertyChanged(nameof(LyricsLines));
        OnPropertyChanged(nameof(LyricsExist));
        OnPropertyChanged(nameof(IsSynchronizedLyrics));
        OnPropertyChanged(nameof(PlainLyrics));
        NotifyLyricsAvailabilityChanged();
    }

    [RelayCommand]
    private void StopPlayback()
    {
        _player.Stop(true);
        Mode = EPlaybackMode.None;
    }

    [RelayCommand]
    public void SetSleepTimer(int minutes)
    {
        _playerSleepModeService.StartSleepTimer(minutes);
        _messenger.Send(new ShowNotificationMessage() { Message = _resourceLoader.GetString("notification_sleepTimer_Start")!, Type = NotificationType.Informational });
    }

    [RelayCommand]
    public void StopSleepTimer()
    {
        _playerSleepModeService.StopSleepTimer();

        _messenger.Send(new ShowNotificationMessage() { Message = _resourceLoader.GetString("notification_sleepTimer_Stop")!, Type = NotificationType.Informational });
    }

    [RelayCommand]
    public void TogglePlayPause()
    {
        if (_player.PlaybackState == EPlaybackState.Paused)
            _player.Play();
        else if (_player.PlaybackState == EPlaybackState.Playing)
            _player.Pause();
    }

    [RelayCommand]
    public async Task SkipNextAsync()
    {
        if (!CanSkipNext || CurrentTrack == null)
            return;

        CanSkipNext = false;

        await _mediator.Send(new UpdateSkipCountRequest { TrackId = CurrentTrack.Track.Id });
        _player.Skip();
    }

    [RelayCommand]
    public void SkipPrevious()
    {
        if (!CanSkipPrevious)
            return;

        _player.Previous();
        CanSkipPrevious = _player.CanPrevious;
    }

    [RelayCommand]
    private void OpenListening()
    {
        _navigationService.NavigateToListening();

        if (_fullScreenState.IsFullScreen)
            DisableFullScreen();
    }

    [RelayCommand]
    private void Fullscreen()
    {
        _fullScreenState.Toggle();
    }

    [RelayCommand]
    private void EnableFullScreen()
    {
        _fullScreenState.Set(true);
    }

    [RelayCommand]
    private void DisableFullScreen()
    {
        _fullScreenState.Set(false);
    }

    [RelayCommand]
    private void CompactMode()
    {
        _messenger.Send(new CompactModeMessage());
    }

    [RelayCommand]
    private void Mute()
    {
        IsMuted = !IsMuted;
    }

    [RelayCommand]
    private void ToggleEqualizer() => _equalizerWindowService.ShowOrActivate();

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (disposing)
        {
            foreach (IDisposable subscription in _subscriptions)
                subscription.Dispose();
            _subscriptions.Clear();
            _fullScreenState.Dispose();

            if (_stateManager != null)
                _stateManager.PropertyChanged -= OnStateManagerPropertyChanged;

            _playerSleepModeService.SleepTimerStateChanged -= OnSleepTimerStateChanged;

            _timerManager?.Dispose();
            _equalizerWindowService.Close();
        }

        _disposed = true;
    }
}