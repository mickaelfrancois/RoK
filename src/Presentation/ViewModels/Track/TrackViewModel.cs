using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Rok.Application.Dto.Lyrics;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Features.Tracks.Services;
using Rok.Application.Player;
using Rok.Application.Services.Filters;
using Rok.Application.Services.Grouping;
using Rok.ViewModels.Track.Services;

namespace Rok.ViewModels.Track;

public partial class TrackViewModel : ObservableObject, IDisposable, IFilterableTrack, IGroupableTrack
{
    private readonly ResourceLoader _resourceLoader;
    private readonly IPlayerService _playerService;
    private readonly IDialogService _dialogService;
    private readonly IBackdropLoader _backdropLoader;
    private readonly IAppOptions _appOptions;
    private readonly ITitleCasingService _titleCasing;
    private CasedText _displayTitle;
    private CasedText _displayAlbumName;
    private readonly TrackDetailDataLoader _dataLoader;
    private readonly TrackLyricsService _lyricsService;
    private readonly TrackScoreService _scoreService;
    private readonly TrackEditService _editService;
    private readonly TrackNavigationService _navigationService;
    private readonly IMessenger _messenger;
    private readonly ILogger<TrackViewModel> _logger;
    private readonly IDisposable _trackScoreUpdateSubscription;
    private LyricsModel? _lyrics;
    private ELyricsType? _lyricsType;
    public IPlaylistMenuService PlaylistMenuService { get; }
    public TrackDto Track { get; private set; } = new();


    [ObservableProperty]
    public partial BitmapImage? Backdrop { get; set; }

    [ObservableProperty]
    public partial bool Listening { get; set; }

    [ObservableProperty]
    public partial bool IsUpcoming { get; set; }

    public int Score
    {
        get
        {
            if (Track.Score == 0)
                return -1;
            else
                return Track.Score;
        }
        set
        {
            if (Track.Score == value || (Track.Score == 0 && value == -1))
                return;

            if (value == -1)
                Track.Score = 0;
            else
                Track.Score = value;

            OnPropertyChanged(nameof(Score));

            _ = SetScoreAsync(Track.Score);
        }
    }


    public string BitrateStr
    {
        get
        {
            int bitRate = Track.Bitrate;

            if (bitRate > 1000)
                return $"{Track.Bitrate / 1000} kbps";
            else if (bitRate > 0)
                return $"{bitRate} bps";
            else
                return "";
        }
    }

    public string SizeStr
    {
        get
        {
            long size = Track.Size;

            if (size >= 1073741824)
                return $"{size / 1073741824.0:F2} GB";
            else if (size >= 1048576)
                return $"{size / 1048576.0:F2} MB";
            else if (size >= 1024)
                return $"{size / 1024.0:F2} KB";
            else if (size > 0)
                return $"{size} B";
            else
                return "";
        }
    }

    public string DurationStr
    {
        get
        {
            TimeSpan time = TimeSpan.FromSeconds(Track.Duration);
            return time.Hours > 0 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"mm\:ss");
        }
    }

    /// <summary>Duration, bitrate and size on one line, skipping what the file does not tell.</summary>
    public string HeaderSummary => TrackDetailFormatter.JoinSummary(DurationStr, BitrateStr, SizeStr);

    public string ListenCountText => Track.ListenCount.ToString(CultureInfo.CurrentCulture);

    public string LastListenText => TrackDetailFormatter.FormatDate(Track.LastListen, CultureInfo.CurrentCulture);

    public string SkipCountText => Track.SkipCount.ToString(CultureInfo.CurrentCulture);

    public string LastSkipText => TrackDetailFormatter.FormatDate(Track.LastSkip, CultureInfo.CurrentCulture);

    public string MusicBrainzIdText => TrackDetailFormatter.FormatOptional(Track.MusicBrainzID);

    public int? TrackNumber => Track.TrackNumber;

    public string TrackNumberStr
    {
        get
        {
            if (!Track.TrackNumber.HasValue)
                return "00";

            return Track.TrackNumber.Value.ToString().PadLeft(2, '0') + ".";
        }
    }

    public string Title
    {
        get
        {
            if (string.IsNullOrEmpty(Track.Title))
                return _resourceLoader.GetString("noTitle");
            else
                return Track.Title;
        }
    }

    /// <summary>Gets the title as displayed (capitalization applied, <c>noTitle</c> fallback for an empty one). <see cref="Title"/> stays raw.</summary>
    public string DisplayTitle
    {
        get
        {
            if (string.IsNullOrEmpty(Track.Title))
                return _resourceLoader.GetString("noTitle");

            return _displayTitle.Get(_titleCasing, Track.Title);
        }
    }

    public string AlbumName => Track.AlbumName;

    /// <summary>Gets the album name as displayed (capitalization applied). <see cref="AlbumName"/> stays raw.</summary>
    public string DisplayAlbumName => _displayAlbumName.Get(_titleCasing, Track.AlbumName);

    public string ArtistName => Track.ArtistName;

    public string PlainLyrics => _lyrics?.PlainLyrics ?? string.Empty;

    public ELyricsType LyricsType
    {
        get
        {
            _lyricsType ??= _lyricsService.CheckLyricsType(Track.MusicFile);
            return _lyricsType.Value;
        }
    }

    public bool LyricsExists => LyricsType != ELyricsType.None;

    public bool Listened { get; set; }

    public bool IsArtistFavorite => Track.IsArtistFavorite;

    public bool IsAlbumFavorite => Track.IsAlbumFavorite;

    public bool IsLive => Track.IsLive;

    /// <summary>Gets whether the user turned on the writing of tags in the files.</summary>
    public bool CanEditTags => _appOptions.WriteTagsEnabled;

    public long? GenreId => Track.GenreId;

    public int ListenCount => Track.ListenCount;

    public bool IsGenreFavorite => Track.IsGenreFavorite;

    public List<string> Tags => new();

    string IGroupableTrack.Title => Track.Title;
    string IGroupableTrack.AlbumName => Track.AlbumName;
    string IGroupableTrack.ArtistName => Track.ArtistName;
    string? IGroupableTrack.GenreName => Track.GenreName;
    //int IGroupableTrack.Score => Track.Score;
    int? IGroupableTrack.TrackNumber => Track.TrackNumber;
    string? IGroupable.CountryCode => Track.CountryCode;
    DateTime IGroupable.CreatDate => Track.CreatDate;
    DateTime? IGroupable.LastListen => Track.LastListen;

    public TrackViewModel(
        IBackdropLoader backdropLoader,
        IPlaylistMenuService playlistMenuService,
        ResourceLoader resourceLoader,
        IDialogService dialogService,
        IPlayerService playerService,
        TrackDetailDataLoader dataLoader,
        TrackLyricsService lyricsService,
        TrackScoreService scoreService,
        TrackEditService editService,
        TrackNavigationService navigationService,
        IAppOptions appOptions,
        ITitleCasingService titleCasing,
        IMessenger messenger,
        ILogger<TrackViewModel> logger)
    {
        _backdropLoader = Guard.NotNull(backdropLoader);
        PlaylistMenuService = Guard.NotNull(playlistMenuService);
        _resourceLoader = Guard.NotNull(resourceLoader);
        _dialogService = Guard.NotNull(dialogService);
        _playerService = Guard.NotNull(playerService);
        _dataLoader = Guard.NotNull(dataLoader);
        _lyricsService = Guard.NotNull(lyricsService);
        _scoreService = Guard.NotNull(scoreService);
        _editService = Guard.NotNull(editService);
        _navigationService = Guard.NotNull(navigationService);
        _appOptions = Guard.NotNull(appOptions);
        _titleCasing = Guard.NotNull(titleCasing);
        _messenger = Guard.NotNull(messenger);
        _logger = Guard.NotNull(logger);

        _trackScoreUpdateSubscription = new WeakScoreSubscription(this, _messenger);
    }

    public async Task LoadDataAsync(long trackId)
    {
        TrackDto? track = await _dataLoader.LoadTrackAsync(trackId);
        if (track == null)
            return;

        Track = track;
        LoadBackdrop();
        _lyricsType = _lyricsService.CheckLyricsType(Track.MusicFile);

        OnPropertyChanged(string.Empty);

        if (_lyricsType == ELyricsType.None)
            _ = FetchMissingLyricsAsync();
    }

    private async Task FetchMissingLyricsAsync()
    {
        try
        {
            await GetLyricsFromAPIAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch the lyrics of track {TrackId}.", Track.Id);
        }
    }

    public void SetData(TrackDto track)
    {
        Track = track;
    }

    /// <summary>Raises the change notifications of the displayed title and album name, after the casing mode changed.</summary>
    public void RefreshDisplayCasing()
    {
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DisplayAlbumName));
    }

    private void TrackScoreUpdateMessageHandle(TrackScoreUpdateMessage message)
    {
        if (message.TrackId != Track.Id)
            return;

        Track.Score = message.Score;
        OnPropertyChanged(nameof(Score));
    }

    private Task SetScoreAsync(int score)
    {
        return _scoreService.UpdateScoreAsync(Track.Id, score);
    }

    public async Task LoadLyricsAsync()
    {
        if (LyricsExists)
        {
            _lyrics = await _lyricsService.LoadLyricsAsync(Track.MusicFile);
            OnPropertyChanged(nameof(PlainLyrics));
        }
    }

    private async Task GetLyricsFromAPIAsync()
    {
        bool success = await _lyricsService.GetAndSaveLyricsFromApiAsync(Track);

        if (success)
        {
            Track.GetLyricsLastAttempt = DateTime.UtcNow;

            DispatcherQueue dispatcher = DispatcherQueue.GetForCurrentThread();
            if (dispatcher != null)
            {
                dispatcher.TryEnqueue(() =>
                {
                    _lyricsType = null;
                    OnPropertyChanged(nameof(LyricsType));
                    OnPropertyChanged(nameof(LyricsExists));
                });
            }
            else
            {
                _lyricsType = null;
                OnPropertyChanged(nameof(LyricsType));
                OnPropertyChanged(nameof(LyricsExists));
            }
        }
    }

    public void LoadBackdrop()
    {
        if (Track.Id <= 0)
            return;

        _backdropLoader.LoadBackdrop(Track.ArtistName, (BitmapImage? backdropImage) =>
        {
            Backdrop = backdropImage;
        });
    }



    [RelayCommand]
    private void ArtistOpen()
    {
        if (Track.ArtistId.HasValue)
            _navigationService.NavigateToArtist(Track.ArtistId);
    }

    [RelayCommand]
    private void AlbumOpen()
    {
        if (Track.AlbumId.HasValue)
            _navigationService.NavigateToAlbum(Track.AlbumId);
    }

    [RelayCommand]
    private void GenreOpen()
    {
        if (Track.GenreId.HasValue)
            _navigationService.NavigateToGenre(Track.GenreId);
    }

    [RelayCommand]
    private void TrackOpen()
    {
        _navigationService.NavigateToTrack(Track.Id);
    }

    [RelayCommand]
    private async Task LyricsOpenAsync()
    {
        await LoadLyricsAsync();

        string lyrics = _lyrics?.DisplayText ?? string.Empty;

        if (!string.IsNullOrEmpty(lyrics))
        {
            string? rawLanguage = Windows.Globalization.ApplicationLanguages.Languages.FirstOrDefault();
            string language = LanguageHelpers.NormalizeLanguageCode(rawLanguage, "fr");

            await _dialogService.ShowTextAsync($"{ArtistName} - {DisplayTitle}", lyrics, showTranslateButton: _appOptions.NovaApiEnabled, language);
        }
    }

    [RelayCommand]
    private async Task EditAsync()
    {
        TrackEditValues current = new(Track.Id, Track.Title, Track.TrackNumber, Track.Disc, Track.Composers, Track.Bpm);
        TrackEditSaved? saved = await _editService.EditAsync(current);

        if (saved is null)
            return;

        Track.Title = saved.Title;
        Track.TrackNumber = saved.TrackNumber;
        Track.Disc = saved.Disc;
        Track.Composers = saved.Composers;
        Track.Bpm = saved.Bpm;
        Track.FileDate = saved.FileDate;
        Track.Size = saved.Size;

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TrackNumber));
        OnPropertyChanged(nameof(TrackNumberStr));
        OnPropertyChanged(nameof(SizeStr));
        OnPropertyChanged(nameof(HeaderSummary));
        OnPropertyChanged(nameof(Track));
    }

    [RelayCommand]
    private void Listen()
    {
        if (Track != null)
            _playerService.LoadPlaylist([Track]);
    }


    private bool disposedValue = false;

    protected virtual void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
                _trackScoreUpdateSubscription.Dispose();

            disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Relays score updates without letting the singleton messenger keep the row alive: rows
    /// that nobody disposes are collected, and their entry is removed at the next message.
    /// </summary>
    private sealed class WeakScoreSubscription : IDisposable
    {
        private readonly WeakReference<TrackViewModel> _target;
        private IDisposable? _token;

        public WeakScoreSubscription(TrackViewModel target, IMessenger messenger)
        {
            _target = new WeakReference<TrackViewModel>(target);
            _token = messenger.Subscribe<TrackScoreUpdateMessage>(OnMessage);
        }

        private void OnMessage(TrackScoreUpdateMessage message)
        {
            if (_target.TryGetTarget(out TrackViewModel? target))
                target.TrackScoreUpdateMessageHandle(message);
            else
                Dispose();
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _token, null)?.Dispose();
        }
    }
}