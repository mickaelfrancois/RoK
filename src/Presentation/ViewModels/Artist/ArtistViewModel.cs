using System.Collections.Specialized;
using System.Globalization;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Artists.Services;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Player;
using Rok.Application.Randomizer;
using Rok.Application.Services.Filters;
using Rok.Application.Services.Grouping;
using Rok.Commons;
using Rok.Infrastructure.Files;
using Rok.ViewModels.Album;
using Rok.ViewModels.Artist.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.Listening.Services;
using Rok.ViewModels.Track;

namespace Rok.ViewModels.Artist;

public partial class ArtistViewModel : ObservableObject, IFilterableArtist, IGroupableArtist
{
    private readonly NavigationService _navigationService;
    private readonly IStringResourceProvider _resourceLoader;
    private readonly ILogger<ArtistViewModel> _logger;
    private readonly IPlayerService _playerService;
    private readonly IBackdropLoader _backdropLoader;
    private readonly IDialogService _dialogService;
    private readonly IAppOptions _appOptions;

    private readonly ArtistDataLoader _dataLoader;
    private readonly ArtistPictureService _pictureService;
    private readonly IArtistApiService _apiService;
    private readonly ArtistStatisticsService _statisticsService;
    private readonly ArtistEditService _editService;
    private readonly BackdropPicture _backdropPicture;
    private readonly IDominantColorCalculator _dominantColorCalculator;
    private readonly IMessenger _messenger;
    private readonly ArtistMergeNotifier _mergeNotifier;
    private readonly ITelemetryClient _telemetryClient;

    private IEnumerable<TrackDto>? _tracks = null;
    private CancellationTokenSource _navigationCts = new();

    public IPlaylistMenuService PlaylistMenuService { get; }
    private ArtistDto _artist = new();

    public ArtistDto Artist
    {
        get => _artist;
        private set
        {
            if (SetProperty(ref _artist, value))
                NotifyArtistDerivedProperties();
        }
    }

    public RangeObservableCollection<TrackViewModel> Tracks { get; } = [];
    public RangeObservableCollection<AlbumViewModel> Albums { get; } = [];

    /// <summary>Gets a value indicating whether an interrupted rename can be finished: one is pending and writing tags is on.</summary>
    public bool ShowPendingRename => !string.IsNullOrEmpty(Artist.RenamePendingFrom) && _appOptions.WriteTagsEnabled;

    /// <summary>Gets a value indicating whether the artist can be merged with another: writing tags is on and no rename is pending.</summary>
    public bool CanMerge => _appOptions.WriteTagsEnabled && string.IsNullOrEmpty(Artist.RenamePendingFrom);

    private bool CanExecuteMerge => IsEntityLoaded && CanMerge;

    public bool HasNoAlbums => LoadState == DetailLoadState.Loaded && Albums.Count == 0;
    public bool HasNoTracks => LoadState == DetailLoadState.Loaded && Tracks.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotFound))]
    [NotifyPropertyChangedFor(nameof(HasNoAlbums))]
    [NotifyPropertyChangedFor(nameof(HasNoTracks))]
    [NotifyCanExecuteChangedFor(nameof(ArtistOpenCommand))]
    [NotifyCanExecuteChangedFor(nameof(GenreOpenCommand))]
    [NotifyCanExecuteChangedFor(nameof(ListenCommand))]
    [NotifyCanExecuteChangedFor(nameof(ArtistFavoriteCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenOfficialSiteCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditArtistCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResumeRenameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResumeTagWriteCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshFromApiCommand))]
    [NotifyCanExecuteChangedFor(nameof(MergeWithCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectPictureCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenUrlCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenBiographyCommand))]
    public partial DetailLoadState LoadState { get; set; } = DetailLoadState.Loading;

    public bool IsNotFound => LoadState == DetailLoadState.NotFound;

    private bool IsEntityLoaded => LoadState == DetailLoadState.Loaded;

    private bool CanExecuteRefreshFromApi => IsEntityLoaded && !Artist.IsLock;

    /// <summary>Gets or sets a value indicating whether some files of the artist still wait for a genre write.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPendingTagWrite))]
    public partial bool HasPendingTagWrite { get; set; }

    /// <summary>Gets a value indicating whether an interrupted genre write can be finished: one is pending and writing tags is on.</summary>
    public bool ShowPendingTagWrite => HasPendingTagWrite && _appOptions.WriteTagsEnabled;

    public ListeningStatsViewModel ListeningStats { get; } = new();


    public bool IsFavorite
    {
        get => Artist.IsFavorite;
        set => SetProperty(Artist.IsFavorite, value, Artist, (artist, val) => artist.IsFavorite = val);
    }

    [ObservableProperty]
    public partial Windows.UI.Color DominantColor { get; set; }
    private int _dominantColorCalculating = 0;

    [ObservableProperty]
    public partial BitmapImage? Backdrop { get; set; }

    public string SubTitle
    {
        get
        {
            string label = "";
            string separator = "";

            if (Artist.TrackCount > 0)
            {
                label += $"{Artist.TrackCount} ";

                if (Artist.TrackCount > 1)
                    label += _resourceLoader.GetString("tracks");
                else
                    label += _resourceLoader.GetString("track");
                separator = " · ";
            }

            if (Artist.AlbumCount > 0)
            {
                label += $"{separator}{Artist.AlbumCount} ";
                if (Artist.AlbumCount > 1)
                    label += _resourceLoader.GetString("albums");
                else
                    label += _resourceLoader.GetString("album");
                separator = " · ";
            }

            if (Artist.BestofCount > 0)
            {
                label += $"{separator}{Artist.BestofCount} ";
                if (Artist.BestofCount > 1)
                    label += _resourceLoader.GetString("bestOf");
                else
                    label += _resourceLoader.GetString("bestOf");
                separator = " · ";
            }

            if (Artist.LiveCount > 0)
            {
                label += $"{separator}{Artist.LiveCount} ";
                if (Artist.LiveCount > 1)
                    label += _resourceLoader.GetString("live");
                else
                    label += _resourceLoader.GetString("live");
                separator = " · ";
            }

            if (Artist.CompilationCount > 0)
            {
                label += $"{separator}{Artist.CompilationCount} ";
                if (Artist.CompilationCount > 1)
                    label += _resourceLoader.GetString("compilations");
                else
                    label += _resourceLoader.GetString("compilation");
                separator = " · ";
            }

            if (Artist.TotalDurationSeconds > 0)
            {
                label += separator + DurationTotal + " min";
            }

            return label;
        }
    }

    public string ListenStats
    {
        get
        {
            string label = "";

            if (Artist.ListenCount > 0)
            {
                label += _resourceLoader.GetString("listenCount") + " "
                                + Artist.ListenCount + " "
                                + _resourceLoader.GetString("listenCountTimes") + ", "
                                + _resourceLoader.GetString("lastListen") + " "
                               + Artist.LastListen?.ToString("g");
            }

            return label;
        }
    }

    public string ActiveYears
    {
        get
        {
            bool formedYearDefined = Artist.FormedYear.HasValue && Artist.FormedYear.GetValueOrDefault(0) > 0;

            if (formedYearDefined && Artist.DiedYear.GetValueOrDefault(0) > 0)
                return $"{Artist.FormedYear} - {Artist.DiedYear}";
            if (formedYearDefined && Artist.Disbanded)
                return $"{Artist.FormedYear} -";
            if (formedYearDefined)
                return Artist.FormedYear!.Value.ToString();

            if (Artist.YearMini.HasValue && Artist.YearMaxi.HasValue)
                return $"{Artist.YearMini} - {Artist.YearMaxi}";

            if (Artist.YearMini.HasValue)
                return $"{Artist.YearMini}";

            if (Artist.YearMaxi.HasValue)
                return $"{Artist.YearMaxi}";

            return string.Empty;
        }
    }

    /// <summary>Album count, track count and total duration, rendered with the same localized formats as the Listening header.</summary>
    public string HeaderSummary
    {
        get
        {
            ListeningSummaryLabels labels = new(
                _resourceLoader.GetString("listeningSummaryTrack"),
                _resourceLoader.GetString("listeningSummaryTracks"),
                _resourceLoader.GetString("listeningSummaryHoursMinutes"),
                _resourceLoader.GetString("listeningSummaryHours"),
                _resourceLoader.GetString("listeningSummaryMinutes"),
                _resourceLoader.GetString("listeningSummaryEndsAt"));

            string albums = AlbumKindSummary.Format(_resourceLoader, Artist.AlbumCount, Artist.BestofCount, Artist.LiveCount, Artist.CompilationCount);

            string tracks = ListeningQueueSummaryFormatter.FormatOverview(new ListeningQueueSummary(Artist.TrackCount, Artist.TotalDurationSeconds, null), labels, CultureInfo.CurrentCulture);

            return string.Join(" · ", new[] { albums, tracks }.Where(part => part.Length > 0));
        }
    }

    public bool HasActiveYears => ActiveYears.Length > 0;

    public string GenreName => Artist.GenreName;

    public bool HasGenre => Artist.GenreId.HasValue && !string.IsNullOrEmpty(Artist.GenreName);

    public bool ShowActiveYearsSeparator => HasGenre && HasActiveYears;

    public string CountryName => Artist.CountryName;

    public bool HasCountry => !string.IsNullOrEmpty(Artist.CountryCode);

    public bool HasLinks => new[]
    {
        Artist.OfficialSiteUrl, Artist.LastFmUrl, Artist.WikipediaUrl, Artist.FacebookUrl, Artist.InstagramUrl,
        Artist.TwitterUrl, Artist.ThreadsUrl, Artist.TiktokUrl, Artist.YoutubeUrl
    }.Any(url => !string.IsNullOrWhiteSpace(url));

    public string ArtistFavoriteLabel => ListeningHeaderLabels.FavoriteToggle(
        Artist.Name, IsFavorite, _resourceLoader.GetString("listeningFavoriteAdd"), _resourceLoader.GetString("listeningFavoriteRemove"));

    public string DurationTotal
    {
        get
        {
            TimeSpan time = TimeSpan.FromSeconds(Artist.TotalDurationSeconds);
            int roundedMinutes = (int)Math.Round(time.TotalMinutes);
            return roundedMinutes.ToString();
        }
    }

    private BitmapImage? _picture = null;
    private bool _pictureLoaded;
    public BitmapImage? Picture
    {
        get
        {
            if (!_pictureLoaded)
                LoadPicture();

            return _picture;
        }
        set
        {
            SetProperty(ref _picture, value);
            OnPropertyChanged(nameof(IsPictureAvailable));
        }
    }

    public bool IsPictureAvailable => _picture != null;

    public long? GenreId => Artist.GenreId;

    public int ListenCount => Artist.ListenCount;

    public bool IsGenreFavorite => Artist.IsGenreFavorite;

    [ObservableProperty]
    public partial bool IsNew { get; set; }

    [ObservableProperty]
    public partial bool ShowNewBadge { get; set; }

    public List<string> Tags => Artist.GetTags();

    string IGroupableArtist.Name => Artist.Name;
    int? IGroupableArtist.YearMini => Artist.YearMini;
    string? IGroupable.CountryCode => Artist.CountryCode;
    DateTime IGroupable.CreatDate => Artist.CreatDate;
    DateTime? IGroupable.LastListen => Artist.LastListen;

    /// <summary>
    /// Raises the notifications of everything computed from <see cref="Artist"/>. Needed after the
    /// DTO is mutated in place, which <see cref="SetProperty{T}(ref T, T, string?)"/> cannot see.
    /// </summary>
    private void NotifyArtistDerivedProperties()
    {
        OnPropertyChanged(nameof(SubTitle));
        OnPropertyChanged(nameof(ActiveYears));
        OnPropertyChanged(nameof(DurationTotal));
        OnPropertyChanged(nameof(Tags));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(HeaderSummary));
        OnPropertyChanged(nameof(HasActiveYears));
        OnPropertyChanged(nameof(GenreName));
        OnPropertyChanged(nameof(HasGenre));
        OnPropertyChanged(nameof(ShowActiveYearsSeparator));
        OnPropertyChanged(nameof(CountryName));
        OnPropertyChanged(nameof(HasCountry));
        OnPropertyChanged(nameof(HasLinks));
        OnPropertyChanged(nameof(ArtistFavoriteLabel));
        OnPropertyChanged(nameof(ShowPendingRename));
        OnPropertyChanged(nameof(ShowPendingTagWrite));
        OnPropertyChanged(nameof(CanMerge));
        MergeWithCommand.NotifyCanExecuteChanged();
        RefreshFromApiCommand.NotifyCanExecuteChanged();
    }

    public override string ToString() => Artist?.Name ?? string.Empty;


    public ArtistViewModel(
        IBackdropLoader backdropLoader,
        NavigationService navigationService,
        IPlayerService playerService,
        IDialogService dialogService,
        IStringResourceProvider resourceLoader,
        ArtistDataLoader dataLoader,
        ArtistPictureService pictureService,
        IArtistApiService apiService,
        ArtistStatisticsService statisticsService,
        IDominantColorCalculator dominantColorCalculator,
        ArtistEditService editService,
        BackdropPicture backdropPicture,
        IAppOptions appOptions,
        IPlaylistMenuService playlistMenuService,
        IMessenger messenger,
        ArtistMergeNotifier mergeNotifier,
        ITelemetryClient telemetryClient,
        ILogger<ArtistViewModel> logger)
    {
        _telemetryClient = Guard.NotNull(telemetryClient);
        _mergeNotifier = Guard.NotNull(mergeNotifier);
        _backdropLoader = Guard.NotNull(backdropLoader);
        _navigationService = Guard.NotNull(navigationService);
        _playerService = Guard.NotNull(playerService);
        _dialogService = Guard.NotNull(dialogService);
        _resourceLoader = Guard.NotNull(resourceLoader);
        _dataLoader = Guard.NotNull(dataLoader);
        _pictureService = Guard.NotNull(pictureService);
        _messenger = Guard.NotNull(messenger);
        _apiService = Guard.NotNull(apiService);
        _statisticsService = Guard.NotNull(statisticsService);
        _dominantColorCalculator = Guard.NotNull(dominantColorCalculator);
        _editService = Guard.NotNull(editService);
        _backdropPicture = Guard.NotNull(backdropPicture);
        _appOptions = Guard.NotNull(appOptions);
        PlaylistMenuService = Guard.NotNull(playlistMenuService);
        _logger = Guard.NotNull(logger);
    }


    public void SetData(ArtistDto artist)
    {
        Artist = Guard.NotNull(artist);

        // List tiles reuse this view model and never go through LoadDataAsync: without this the
        // whole carousel would sit with disabled commands.
        LoadState = DetailLoadState.Loaded;

        IsNew = Artist.CreatDate > DateTime.UtcNow.AddDays(-_appOptions.ArtistRecentThresholdDays);

        UpdateDominantColor();
    }

    private void UpdateDominantColor()
    {
        DominantColor = Artist.PictureDominantColor.HasValue
            ? ColorHelper.FromArgb(Artist.PictureDominantColor.Value)
            : default;
    }

    public async Task LoadDataAsync(long artistId, bool loadAlbums = true, bool loadTracks = true, bool fetchApi = true)
    {
        LoadState = DetailLoadState.Loading;
        HasPendingTagWrite = false;

        CancellationToken cancellationToken = InitNavigationCancellation();

        Stopwatch stopwatch = new();
        stopwatch.Start();

        bool artistLoaded = await LoadArtistAsync(artistId, cancellationToken);

        if (!artistLoaded || cancellationToken.IsCancellationRequested)
            return;

        if (loadAlbums)
            await LoadAlbumsAsync(artistId, cancellationToken);

        if (cancellationToken.IsCancellationRequested)
            return;

        if (loadTracks)
            await LoadTracksAsync(artistId, cancellationToken);

        if (cancellationToken.IsCancellationRequested)
            return;

        if (loadAlbums && loadTracks)
            await UpdateStatisticsIfNeededAsync();

        if (cancellationToken.IsCancellationRequested)
            return;

        if (loadAlbums)
            await LoadListeningStatsAsync();

        if (cancellationToken.IsCancellationRequested)
            return;

        if (fetchApi)
            await GetDataFromApiAsync();

        if (cancellationToken.IsCancellationRequested)
            return;

        await CalculatePictureDominantColorAsync();

        stopwatch.Stop();
        _logger.LogInformation("Artist {ArtistId} loaded in {ElapsedMilliseconds} ms (albums: {LoadAlbums}, tracks: {LoadTracks}, api: {FetchApi})",
                                artistId, stopwatch.ElapsedMilliseconds, loadAlbums, loadTracks, fetchApi);
    }

    public void OnNavigatedFrom()
    {
        InitNavigationCancellation();
        Backdrop = null;
    }


    private CancellationToken InitNavigationCancellation()
    {
        _navigationCts.Cancel();
        _navigationCts.Dispose();
        _navigationCts = new CancellationTokenSource();
        return _navigationCts.Token;
    }


    private async Task<bool> LoadArtistAsync(long artistId, CancellationToken cancellationToken)
    {
        ArtistDto? artist = await _dataLoader.LoadArtistAsync(artistId);
        if (artist == null)
        {
            LoadState = DetailLoadState.NotFound;
            return false;
        }

        bool hasPendingTagWrite = await _editService.HasPendingTagWriteAsync(artistId);

        if (cancellationToken.IsCancellationRequested)
            return false;

        Artist = artist;
        HasPendingTagWrite = hasPendingTagWrite;
        LoadState = DetailLoadState.Loaded;

        IsNew = Artist.CreatDate > DateTime.UtcNow.AddDays(-_appOptions.ArtistRecentThresholdDays);

        UpdateDominantColor();
        LoadBackdrop();

        return true;
    }

    private async Task LoadListeningStatsAsync()
    {
        HashSet<long> listenedAlbumIds = [];

        try
        {
            ListeningStatsDto stats = await _dataLoader.LoadListeningStatsAsync(Artist.Id);
            ListeningStats.SetStats(stats);
            listenedAlbumIds = stats.ListenedAlbumIds.ToHashSet();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load listening stats for artist {ArtistId}", Artist.Id);
        }

        // An album counts as listened from either source: the legacy counter (history predating
        // listening events, resettable by the user) or a completed listening event.
        int listenedCount = Albums.Count(a => a.Album.ListenCount > 0 || listenedAlbumIds.Contains(a.Album.Id));
        ListeningStats.SetProgression(listenedCount, Albums.Count);
    }

    public void LoadPicture()
    {
        _pictureLoaded = true;

        try
        {
            // Return null when there is no real picture so PictureControl shows its themed
            // (artist) vector placeholder instead of a non-theme-aware bitmap fallback.
            Picture = _pictureService.PictureExists(Artist.Name)
                ? _pictureService.LoadPicture(Artist.Name)
                : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load picture for {ArtistName}", Artist.Name);
        }
    }


    public void LoadBackdrop()
    {
        CancellationToken token = _navigationCts.Token;

        _backdropLoader.LoadBackdrop(Artist.Name, (BitmapImage? backdropImage) =>
        {
            if (!token.IsCancellationRequested)
                Backdrop = backdropImage;
        });
    }

    private async Task CalculatePictureDominantColorAsync()
    {
        if (Artist.PictureDominantColor.HasValue)
            return;

        if (Interlocked.Exchange(ref _dominantColorCalculating, 1) == 1)
            return;

        try
        {
            string filePath = _pictureService.GetPictureFilePath(Artist.Name);
            long? packed = await _dominantColorCalculator.CalculateAsync(filePath);

            Artist.PictureDominantColor = packed;
            UpdateDominantColor();

            if (packed.HasValue)
                await _editService.UpdatePictureDominantColorAsync(Artist.Id, packed);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load picture or dominant color for {ArtistName}", Artist.Name);
        }
        finally
        {
            Interlocked.Exchange(ref _dominantColorCalculating, 0);
        }
    }

    private async Task LoadAlbumsAsync(long artistId, CancellationToken cancellationToken)
    {
        List<AlbumViewModel> albums = await _dataLoader.LoadAlbumsAsync(artistId);

        if (cancellationToken.IsCancellationRequested)
            return;

        Albums.InitWithAddRange(albums);
        OnPropertyChanged(nameof(HasNoAlbums));
    }

    private async Task LoadTracksAsync(long artistId, CancellationToken cancellationToken)
    {
        List<TrackViewModel> tracks = await _dataLoader.LoadTracksAsync(artistId);

        if (cancellationToken.IsCancellationRequested)
            return;

        _tracks = tracks.Select(t => t.Track);
        Tracks.InitWithAddRange(tracks);

        OnPropertyChanged(nameof(HasNoTracks));
        OnPropertyChanged(nameof(DurationTotal));
    }

    private async Task UpdateStatisticsIfNeededAsync()
    {
        bool updated = await _statisticsService.UpdateIfNeededAsync(Artist, Albums, Tracks);
        if (updated)
        {
            NotifyArtistDerivedProperties();
            _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Update));
        }
    }

    private async Task GetDataFromApiAsync()
    {
        CancellationToken token = _navigationCts.Token;

        ArtistApiUpdateResult result = await _apiService.GetAndUpdateArtistDataAsync(Artist, _pictureService, _backdropPicture);

        await ApplyApiResultAsync(result, token);
    }

    private async Task ApplyApiResultAsync(ArtistApiUpdateResult result, CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return;

        if (result.PictureDownloaded)
        {
            LoadPicture();
            _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Picture));
        }

        if (result.BackdropsDownloaded)
            LoadBackdrop();

        if (result.DataUpdated)
        {
            ArtistDto? refreshedArtist = await _dataLoader.ReloadArtistAsync(Artist.Id);
            if (refreshedArtist != null)
            {
                Artist = refreshedArtist;
                UpdateDominantColor();
            }

            _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Update));
        }
    }



    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void ArtistOpen()
    {
        _navigationService.NavigateToArtist(Artist.Id);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void GenreOpen()
    {
        if (Artist.GenreId.HasValue)
            _navigationService.NavigateToGenre(Artist.GenreId.Value);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ListenAsync()
    {
        if (_tracks == null)
            await LoadTracksAsync(Artist.Id, CancellationToken.None);

        if (_tracks?.Any() == true)
        {
            List<TrackDto> tracks = _tracks.ToList();
            TracksRandomizer.Randomize(tracks);
            _playerService.LoadPlaylist(tracks);
        }
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ArtistFavoriteAsync()
    {
        bool newFavoriteState = !Artist.IsFavorite;
        await _editService.UpdateFavoriteAsync(Artist, newFavoriteState);

        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(ArtistFavoriteLabel));
        _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Update));
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private Task OpenOfficialSiteAsync()
    {
        return _editService.OpenOfficialSiteAsync(Artist);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task EditArtistAsync()
    {
        ArtistEditResult result = await _editService.EditArtistAsync(Artist);

        if (result.Updated)
        {
            _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Update));
            OnPropertyChanged(nameof(Artist));
            NotifyArtistDerivedProperties();
        }

        if (result.GenreChanged)
            await ApplyGenreWriteAsync(result.GenreOutcome!);

        if (result.MergeApplied)
            await ApplyMergeAsync(result.Merge!);
        else if (result.NameChanged)
            await ApplyRenameAsync(result.Rename!);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ResumeTagWriteAsync()
    {
        ArtistEditResult result = await _editService.ResumeTagWriteAsync(Artist);

        if (result.GenreChanged)
            await ApplyGenreWriteAsync(result.GenreOutcome!);
    }

    [RelayCommand(CanExecute = nameof(CanExecuteRefreshFromApi))]
    private async Task RefreshFromApiAsync()
    {
        CancellationToken token = _navigationCts.Token;

        ArtistApiUpdateResult result = await _apiService.RefreshArtistDataAsync(Artist, _pictureService, _backdropPicture, token);

        _ = _telemetryClient.CaptureEventAsync("Feature", "ArtistRefreshed");

        await ApplyApiResultAsync(result, token);
    }

    private async Task ApplyGenreWriteAsync(AlbumTagWriteOutcome outcome)
    {
        CancellationToken token = _navigationCts.Token;

        HasPendingTagWrite = outcome.State == EArtistRenameState.Partial;

        if (!await ReloadArtistAsync(token))
            return;

        _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Update));

        foreach (long artistId in outcome.UpdatedArtistIds.Where(id => id != Artist.Id))
            _messenger.Send(new ArtistUpdateMessage(artistId, ActionType.Update));

        foreach (AlbumViewModel album in Albums)
            _messenger.Send(new AlbumUpdateMessage(album.Album.Id, ActionType.Update));
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ResumeRenameAsync()
    {
        ArtistEditResult result = await _editService.ResumeRenameAsync(Artist);

        if (result.NameChanged)
            await ApplyRenameAsync(result.Rename!);
    }

    [RelayCommand(CanExecute = nameof(CanExecuteMerge))]
    private async Task MergeWithAsync()
    {
        ArtistMergeOutcome? outcome = await _editService.MergeWithAsync(Artist);

        if (outcome is not null)
            await ApplyMergeAsync(outcome);
    }

    private async Task ApplyMergeAsync(ArtistMergeOutcome outcome)
    {
        CancellationToken token = _navigationCts.Token;
        bool displayedIsMerged = Artist.Id == outcome.DeletedArtistId;

        if (!_mergeNotifier.Publish(outcome))
            return;

        if (displayedIsMerged)
        {
            _navigationService.NavigateToArtist(outcome.ArtistId);
            return;
        }

        await ReloadArtistAsync(token);
    }

    private async Task<bool> ReloadArtistAsync(CancellationToken token)
    {
        ArtistDto? reloaded = await _dataLoader.ReloadArtistAsync(Artist.Id);

        if (reloaded is null || token.IsCancellationRequested)
            return false;

        Artist = reloaded;
        UpdateDominantColor();
        LoadPicture();
        LoadBackdrop();

        await LoadAlbumsAsync(Artist.Id, token);
        await LoadTracksAsync(Artist.Id, token);

        return true;
    }

    private async Task ApplyRenameAsync(ArtistRenameOutcome outcome)
    {
        CancellationToken token = _navigationCts.Token;

        if (!await ReloadArtistAsync(token))
            return;

        _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Update));

        foreach (long playlistId in outcome.ChangedPlaylistIds)
            _messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));

        if (outcome.State is EArtistRenameState.Completed or EArtistRenameState.Partial && !token.IsCancellationRequested)
            await GetDataFromApiAsync();
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task SelectPictureAsync()
    {
        CancellationToken token = _navigationCts.Token;

        BitmapImage? newPicture = await _pictureService.SelectAndSavePictureAsync(Artist.Name);

        if (newPicture is null || token.IsCancellationRequested)
            return;

        Artist.PictureDominantColor = null;
        await CalculatePictureDominantColorAsync();

        Picture = newPicture;

        _ = _telemetryClient.CaptureEventAsync("Feature", "ArtistPictureChanged");

        _messenger.Send(new ArtistUpdateMessage(Artist.Id, ActionType.Picture));
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void OpenUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
            return;

        if (url.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            url = url.Replace("http://", "https://");

        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
            _ = Windows.System.Launcher.LaunchUriAsync(uri);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task OpenBiographyAsync()
    {
        if (!string.IsNullOrEmpty(Artist.Biography))
        {
            string? rawLanguage = Windows.Globalization.ApplicationLanguages.Languages.FirstOrDefault();
            string language = LanguageHelpers.NormalizeLanguageCode(rawLanguage, "fr");

            await _dialogService.ShowTextAsync(Artist.Name, Artist.Biography, showTranslateButton: _appOptions.NovaApiEnabled, language);
        }
    }
}