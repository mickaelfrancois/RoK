using System.Collections.Specialized;
using System.Globalization;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.Albums.Services;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Player;
using Rok.Application.Services.Filters;
using Rok.Application.Services.Grouping;
using Rok.Commons;
using Rok.ViewModels.Album.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.Listening.Services;
using Rok.ViewModels.Track;
using AlbumTagWriteOutcome = Rok.Application.Features.Albums.Edit.AlbumTagWriteOutcome;

namespace Rok.ViewModels.Album;

public partial class AlbumViewModel : ObservableObject, IFilterableAlbum, IGroupableAlbum
{
    private readonly NavigationService _navigationService;
    private readonly IStringResourceProvider _resourceLoader;
    private readonly IPlayerService _playerService;
    private readonly ILogger<AlbumViewModel> _logger;
    private readonly IBackdropLoader _backdropLoader;
    private readonly IDialogService _dialogService;
    private readonly IAppOptions _appOptions;
    private readonly ITitleCasingService _titleCasing;
    private CasedText _displayName;

    private readonly AlbumDataLoader _dataLoader;
    private readonly AlbumPictureService _pictureService;
    private readonly IAlbumApiService _apiService;
    private readonly AlbumStatisticsService _statisticsService;
    private readonly AlbumEditService _editService;
    private readonly AlbumReplaceService _replaceService;
    private readonly IDominantColorCalculator _dominantColorCalculator;
    private readonly IMessenger _messenger;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryClient _telemetryClient;

    private CancellationTokenSource _navigationCts = new();

    public RangeObservableCollection<TrackViewModel> Tracks { get; } = [];
    private IEnumerable<TrackDto>? _tracks = null;

    /// <summary>True when the track numbers are unique, so they can label the rows instead of the row index.</summary>
    public bool UseTrackNumbers { get; private set; }

    public bool HasNoTracks => LoadState == DetailLoadState.Loaded && Tracks.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotFound))]
    [NotifyPropertyChangedFor(nameof(HasNoTracks))]
    [NotifyCanExecuteChangedFor(nameof(AlbumOpenCommand))]
    [NotifyCanExecuteChangedFor(nameof(ArtistOpenCommand))]
    [NotifyCanExecuteChangedFor(nameof(GenreOpenCommand))]
    [NotifyCanExecuteChangedFor(nameof(ListenCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShuffleCommand))]
    [NotifyCanExecuteChangedFor(nameof(AlbumFavoriteCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshFromApiCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditAlbumCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResumeTagWriteCommand))]
    [NotifyCanExecuteChangedFor(nameof(MergeWithCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReplaceFromRipCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectPictureCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenUrlCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenBiographyCommand))]
    public partial DetailLoadState LoadState { get; set; } = DetailLoadState.Loading;

    public bool IsNotFound => LoadState == DetailLoadState.NotFound;

    private bool IsEntityLoaded => LoadState == DetailLoadState.Loaded;

    private bool CanExecuteRefreshFromApi => IsEntityLoaded && !Album.IsLock;

    private AlbumDto _album = new();

    public AlbumDto Album
    {
        get => _album;
        private set
        {
            if (SetProperty(ref _album, value))
                NotifyAlbumDerivedProperties();
        }
    }

    public IPlaylistMenuService PlaylistMenuService { get; }

    /// <summary>Gets or sets a value indicating whether some files of the album still wait for a tag write.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPendingTagWrite))]
    [NotifyPropertyChangedFor(nameof(CanMerge))]
    [NotifyCanExecuteChangedFor(nameof(MergeWithCommand))]
    public partial bool HasPendingTagWrite { get; set; }

    /// <summary>Gets a value indicating whether an interrupted write can be finished: one is pending and writing tags is on.</summary>
    public bool ShowPendingTagWrite => HasPendingTagWrite && _appOptions.WriteTagsEnabled;

    /// <summary>Gets a value indicating whether the album can be merged with another: writing tags is on, it is not a compilation and no write is pending.</summary>
    public bool CanMerge => _appOptions.WriteTagsEnabled && !Album.IsCompilation && !HasPendingTagWrite;

    private bool CanExecuteMerge => IsEntityLoaded && CanMerge;

    /// <summary>Gets a value indicating whether the album can be replaced by a rip: the action is turned on by the Features section.</summary>
    public bool CanReplaceFromRip => _replaceService.IsEnabled;

    private bool CanExecuteReplaceFromRip => IsEntityLoaded && CanReplaceFromRip;

    public bool IsFavorite
    {
        get => Album.IsFavorite;
        set => SetProperty(Album.IsFavorite, value, Album, (album, val) => album.IsFavorite = val);
    }

    public long? GenreId => Album.GenreId;

    public int ListenCount => Album.ListenCount;

    public bool IsLive => Album.IsLive;

    public bool IsBestOf => Album.IsBestOf;

    public bool IsCompilation => Album.IsCompilation;

    public bool IsGenreFavorite => Album.IsGenreFavorite;

    public bool IsArtistFavorite => Album.IsArtistFavorite;

    public bool IsAlbumFavorite => Album.IsFavorite;

    public DateTime? ReleaseDate => Album.ReleaseDate;

    [ObservableProperty]
    public partial Windows.UI.Color DominantColor { get; set; }
    private int _dominantColorCalculating = 0;

    [ObservableProperty]
    public partial bool IsNew { get; set; }

    [ObservableProperty]
    public partial bool ShowNewBadge { get; set; }

    [ObservableProperty]
    public partial bool ShowAnniversaryBadge { get; set; }

    [ObservableProperty]
    public partial string AnniversaryTooltip { get; set; } = string.Empty;

    public ListeningStatsViewModel ListeningStats { get; } = new();

    public List<string> Tags => Album.GetTags();

    string IGroupableAlbum.Name => Album.Name;
    string IGroupableAlbum.ArtistName => Album.ArtistName;
    int? IGroupableAlbum.Year => Album.Year;
    string? IGroupable.CountryCode => Album.CountryCode;
    DateTime IGroupable.CreatDate => Album.CreatDate;
    DateTime? IGroupable.LastListen => Album.LastListen;

    [ObservableProperty]
    public partial BitmapImage? Backdrop { get; set; }

    /// <summary>
    /// Raises the notifications of everything computed from <see cref="Album"/>. Needed after the
    /// DTO is mutated in place, which <see cref="SetProperty{T}(ref T, T, string?)"/> cannot see.
    /// </summary>
    private void NotifyAlbumDerivedProperties()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(SubTitle));
        OnPropertyChanged(nameof(ReleaseDateYear));
        OnPropertyChanged(nameof(DurationTotal));
        OnPropertyChanged(nameof(Tags));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(IsArtistFavorite));
        OnPropertyChanged(nameof(HeaderSummary));
        OnPropertyChanged(nameof(YearText));
        OnPropertyChanged(nameof(HasYear));
        OnPropertyChanged(nameof(GenreName));
        OnPropertyChanged(nameof(HasGenre));
        OnPropertyChanged(nameof(HasArtist));
        OnPropertyChanged(nameof(ShowGenreSeparator));
        OnPropertyChanged(nameof(HeaderDetails));
        OnPropertyChanged(nameof(HasDetails));
        OnPropertyChanged(nameof(HasCountry));
        OnPropertyChanged(nameof(CountryName));
        OnPropertyChanged(nameof(AlbumFavoriteLabel));
        OnPropertyChanged(nameof(ShowPendingTagWrite));
        OnPropertyChanged(nameof(CanMerge));
        MergeWithCommand.NotifyCanExecuteChanged();
        RefreshFromApiCommand.NotifyCanExecuteChanged();
    }

    public override string ToString()
    {
        if (Album == null)
            return string.Empty;
        return Album.Name;
    }

    /// <summary>Gets the album name as displayed (capitalization applied). <c>Album.Name</c> stays raw.</summary>
    public string DisplayName => _displayName.Get(_titleCasing, Album.Name);

    public string SubTitle
    {
        get
        {
            string label = "";
            string separator = "";

            if (Album.TrackCount > 0)
            {
                label += $"{Album.TrackCount} ";
                if (Album.TrackCount > 1)
                    label += _resourceLoader.GetString("tracks");
                else
                    label += _resourceLoader.GetString("track");
                separator = " · ";
            }

            if (Album.Duration > 0)
            {
                label += separator + DurationTotal + " min";
                separator = " · ";
            }

            if (!string.IsNullOrEmpty(ReleaseDateYear))
                label += separator + ReleaseDateYear;

            return label;
        }
    }

    /// <summary>Track count and total duration, rendered with the same localized formats as the Listening header.</summary>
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

            return ListeningQueueSummaryFormatter.FormatOverview(new ListeningQueueSummary(Album.TrackCount, Album.Duration, null), labels, CultureInfo.CurrentCulture);
        }
    }

    public string YearText
    {
        get
        {
            int? year = Album.ReleaseDate?.Year ?? Album.Year;

            return year is > 0 ? year.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }
    }

    public bool HasYear => YearText.Length > 0;

    public string GenreName => Album.GenreName;

    public bool HasGenre => Album.GenreId.HasValue && !string.IsNullOrEmpty(Album.GenreName);

    /// <summary>A compilation has no single artist to link to, so the header hides the artist link.</summary>
    public bool HasArtist => !Album.IsCompilation;

    public bool ShowGenreSeparator => HasArtist && HasGenre;

    /// <summary>Label and release format; a format that only repeats a badge or contradicts the album flags (a best of tagged "Compilation" by the metadata API) is left out.</summary>
    public string HeaderDetails => string.Join(" · ", new[] { Album.Label, DisplayedReleaseFormat }.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()));

    private string? DisplayedReleaseFormat => IsRedundantReleaseFormat(Album.ReleaseFormat) ? null : Album.ReleaseFormat;

    private bool IsRedundantReleaseFormat(string? releaseFormat)
    {
        string? format = releaseFormat?.Trim();

        if (string.Equals(format, "Compilation", StringComparison.OrdinalIgnoreCase))
            return true;

        return Album.IsLive && string.Equals(format, "Live", StringComparison.OrdinalIgnoreCase);
    }

    public bool HasDetails => HeaderDetails.Length > 0;

    public bool HasCountry => !string.IsNullOrEmpty(Album.CountryCode);

    public string CountryName => Album.CountryName;

    public string AlbumFavoriteLabel => ListeningHeaderLabels.FavoriteToggle(
        Album.Name, IsFavorite, _resourceLoader.GetString("listeningFavoriteAdd"), _resourceLoader.GetString("listeningFavoriteRemove"));

    public string ReleaseDateYear
    {
        get
        {
            if (Album.ReleaseDate.HasValue)
                return Album.ReleaseDate.Value.Year.ToString();
            else if (Album.Year.HasValue)
                return Album.Year.Value.ToString();

            return "N/A";
        }
    }

    public string DurationTotal
    {
        get
        {
            var time = TimeSpan.FromSeconds(Album.Duration);
            int roundedMinutes = (int)Math.Round(time.TotalMinutes);
            return roundedMinutes.ToString();
        }
    }

    private BitmapImage? _picture = null;
    public BitmapImage? Picture
    {
        get
        {
            if (_picture == null)
                LoadPicture();

            return _picture;
        }
        set => SetProperty(ref _picture, value);
    }

    public AlbumViewModel(
        IBackdropLoader backdropLoader,
        ILastFmClient lastFmClient,
        NavigationService navigationService,
        IPlayerService playerService,
        IStringResourceProvider resourceLoader,
        AlbumDataLoader dataLoader,
        AlbumPictureService pictureService,
        IAlbumApiService apiService,
        AlbumStatisticsService statisticsService,
        IDominantColorCalculator dominantColorCalculator,
        AlbumEditService editService,
        AlbumReplaceService replaceService,
        IAppOptions appOptions,
        ITitleCasingService titleCasing,
        IDialogService dialogService,
        IPlaylistMenuService playlistMenuService,
        IMessenger messenger,
        TimeProvider timeProvider,
        ITelemetryClient telemetryClient,
        ILogger<AlbumViewModel> logger)
    {
        _telemetryClient = Guard.NotNull(telemetryClient);
        _backdropLoader = Guard.NotNull(backdropLoader);
        _navigationService = Guard.NotNull(navigationService);
        _playerService = Guard.NotNull(playerService);
        _resourceLoader = Guard.NotNull(resourceLoader);
        _dataLoader = Guard.NotNull(dataLoader);
        _pictureService = Guard.NotNull(pictureService);
        _apiService = Guard.NotNull(apiService);
        _messenger = Guard.NotNull(messenger);
        _statisticsService = Guard.NotNull(statisticsService);
        _dominantColorCalculator = Guard.NotNull(dominantColorCalculator);
        _editService = Guard.NotNull(editService);
        _replaceService = Guard.NotNull(replaceService);
        _appOptions = Guard.NotNull(appOptions);
        _titleCasing = Guard.NotNull(titleCasing);
        _dialogService = Guard.NotNull(dialogService);
        PlaylistMenuService = Guard.NotNull(playlistMenuService);
        _timeProvider = Guard.NotNull(timeProvider);
        _logger = Guard.NotNull(logger);
    }

    public void SetData(AlbumDto album)
    {
        Album = Guard.NotNull(album);

        // List tiles reuse this view model and never go through LoadDataAsync: without this the
        // whole carousel would sit with disabled commands.
        LoadState = DetailLoadState.Loaded;

        IsNew = Album.CreatDate > DateTime.UtcNow.AddDays(-_appOptions.AlbumRecentThresholdDays);

        UpdateAnniversaryBadge();
        UpdateDominantColor();
    }

    private void UpdateDominantColor()
    {
        DominantColor = Album.PictureDominantColor.HasValue
            ? ColorHelper.FromArgb(Album.PictureDominantColor.Value)
            : default;
    }

    public async Task LoadDataAsync(long albumId)
    {
        LoadState = DetailLoadState.Loading;
        HasPendingTagWrite = false;

        CancellationToken cancellationToken = InitNavigationCancellation();

        Stopwatch stopwatch = new();
        stopwatch.Start();

        bool albumLoaded = await LoadAlbumAsync(albumId);

        if (!albumLoaded || cancellationToken.IsCancellationRequested)
            return;

        await LoadTracksAsync(albumId, cancellationToken);

        if (cancellationToken.IsCancellationRequested)
            return;

        bool hasPendingTagWrite = await _editService.HasPendingTagWriteAsync(albumId);

        if (cancellationToken.IsCancellationRequested)
            return;

        HasPendingTagWrite = hasPendingTagWrite;

        stopwatch.Stop();
        _logger.LogInformation("Album {AlbumId} essential data loaded in {ElapsedMilliseconds} ms", albumId, stopwatch.ElapsedMilliseconds);

        _ = LoadSecondaryDataAsync(albumId, cancellationToken);
    }

    /// <summary>
    /// Loads everything the first render does not need (statistics, API metadata,
    /// dominant color). Runs detached from the navigation path so the header and track
    /// list show up immediately; each panel fills in when its data arrives.
    /// </summary>
    private async Task LoadSecondaryDataAsync(long albumId, CancellationToken cancellationToken)
    {
        try
        {
            Stopwatch stopwatch = new();
            stopwatch.Start();

            await UpdateStatisticsIfNeededAsync();

            if (cancellationToken.IsCancellationRequested)
                return;

            await LoadListeningStatsAsync();

            if (cancellationToken.IsCancellationRequested)
                return;

            await GetDataFromApiAsync();

            if (cancellationToken.IsCancellationRequested)
                return;

            await CalculatePictureDominantColorAsync();

            stopwatch.Stop();
            _logger.LogInformation("Album {AlbumId} secondary data loaded in {ElapsedMilliseconds} ms", albumId, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load secondary data for album {AlbumId}", albumId);
        }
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

    private async Task LoadTracksAsync(long albumId, CancellationToken cancellationToken)
    {
        List<TrackViewModel> tracks = await _dataLoader.LoadTracksAsync(albumId);

        if (cancellationToken.IsCancellationRequested)
            return;

        _tracks = tracks.Select(t => t.Track);
        UseTrackNumbers = AlbumTrackNumbering.CanUseTrackNumbers(tracks.Select(t => t.TrackNumber).ToList());
        Tracks.InitWithAddRange(tracks);
        OnPropertyChanged(nameof(HasNoTracks));
    }

    private async Task<bool> LoadAlbumAsync(long albumId)
    {
        AlbumDto? album = await _dataLoader.LoadAlbumAsync(albumId);
        if (album == null)
        {
            LoadState = DetailLoadState.NotFound;
            return false;
        }

        Album = album;
        LoadState = DetailLoadState.Loaded;

        IsNew = Album.CreatDate > DateTime.UtcNow.AddDays(-_appOptions.AlbumRecentThresholdDays);

        UpdateAnniversaryBadge();
        UpdateDominantColor();
        LoadBackrop();

        return true;
    }

    private void UpdateAnniversaryBadge()
    {
        int? age = AlbumsFilter.GetAnniversaryAge(Album.ReleaseDate, DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime));

        ShowAnniversaryBadge = age is not null;

        if (age is not null)
        {
            string resourceKey = age == 1 ? "albumAnniversaryTooltipOne" : "albumAnniversaryTooltipMany";
            AnniversaryTooltip = string.Format(_resourceLoader.GetString(resourceKey), age);
        }
    }

    private async Task LoadListeningStatsAsync()
    {
        HashSet<long> listenedTrackIds = [];

        try
        {
            ListeningStatsDto stats = await _dataLoader.LoadListeningStatsAsync(Album.Id);
            ListeningStats.SetStats(stats);
            ListeningStats.SetListenCount(ListeningStatsViewModel.ComputeFullAlbumPlayCount(
                Tracks.Select(t => (t.Track.Id, t.Track.ListenCount)),
                stats.CompletedListenCountByTrackId));
            listenedTrackIds = stats.ListenedTrackIds.ToHashSet();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load listening stats for album {AlbumId}", Album.Id);
        }

        // A track counts as listened from either source: the legacy counter (history predating
        // listening events, resettable by the user) or a completed listening event.
        int listenedCount = Tracks.Count(t => t.Track.ListenCount > 0 || listenedTrackIds.Contains(t.Track.Id));
        ListeningStats.SetProgression(listenedCount, Tracks.Count);
    }

    public void LoadPicture()
    {
        try
        {
            Picture = _pictureService.LoadPicture(Album.AlbumPath);

            if (!_pictureService.PictureExists(Album.AlbumPath))
                return;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load picture for {AlbumPath}", Album.AlbumPath);
        }
    }

    private void LoadBackrop()
    {
        CancellationToken token = _navigationCts.Token;

        _backdropLoader.LoadBackdrop(Album.ArtistName, (BitmapImage? backdropImage) =>
        {
            if (!token.IsCancellationRequested)
                Backdrop = backdropImage;
        });
    }

    private async Task CalculatePictureDominantColorAsync()
    {
        if (Album.PictureDominantColor.HasValue)
            return;

        if (Interlocked.Exchange(ref _dominantColorCalculating, 1) == 1)
            return;

        try
        {
            string filePath = _pictureService.GetPictureFilePath(Album.AlbumPath);
            long? packed = await _dominantColorCalculator.CalculateAsync(filePath);

            Album.PictureDominantColor = packed;
            UpdateDominantColor();

            if (packed.HasValue)
                await _editService.UpdatePictureDominantColorAsync(Album.Id, packed);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load picture or dominant color for {AlbumPath}", Album.AlbumPath);
        }
        finally
        {
            Interlocked.Exchange(ref _dominantColorCalculating, 0);
        }
    }

    private async Task UpdateStatisticsIfNeededAsync()
    {
        bool updated = await _statisticsService.UpdateIfNeededAsync(Album, Tracks);

        if (updated)
        {
            NotifyAlbumDerivedProperties();
            _messenger.Send(new AlbumUpdateMessage(Album.Id, ActionType.Update));
        }
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void AlbumOpen()
    {
        _navigationService.NavigateToAlbum(Album.Id);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void ArtistOpen()
    {
        if (Album.ArtistId.HasValue)
            _navigationService.NavigateToArtist(Album.ArtistId.Value);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void GenreOpen()
    {
        if (Album.GenreId.HasValue)
            _navigationService.NavigateToGenre(Album.GenreId.Value);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ListenAsync(TrackViewModel? startTrack = null)
    {
        if (_tracks == null)
            await LoadTracksAsync(Album.Id, CancellationToken.None);

        if (_tracks?.Any() == true)
            _playerService.LoadPlaylist(_tracks.ToList(), startTrack?.Track);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ShuffleAsync()
    {
        if (_tracks == null)
            await LoadTracksAsync(Album.Id, CancellationToken.None);

        if (_tracks?.Any() != true)
            return;

        TrackDto[] shuffled = _tracks.ToArray();
        Random.Shared.Shuffle(shuffled);

        _playerService.LoadPlaylist([.. shuffled]);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task AlbumFavoriteAsync()
    {
        bool newFavoriteState = !Album.IsFavorite;
        await _editService.UpdateFavoriteAsync(Album, newFavoriteState);

        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(AlbumFavoriteLabel));
        _messenger.Send(new AlbumUpdateMessage(Album.Id, ActionType.Update));
    }

    private async Task GetDataFromApiAsync()
    {
        CancellationToken token = _navigationCts.Token;

        AlbumApiUpdateResult result = await _apiService.GetAndUpdateAlbumDataAsync(Album, _pictureService);

        await ApplyApiResultAsync(result, token);
    }

    [RelayCommand(CanExecute = nameof(CanExecuteRefreshFromApi))]
    private async Task RefreshFromApiAsync()
    {
        CancellationToken token = _navigationCts.Token;

        AlbumApiUpdateResult result = await _apiService.RefreshAlbumDataAsync(Album, _pictureService, token);

        _ = _telemetryClient.CaptureEventAsync("Feature", "AlbumRefreshed");

        await ApplyApiResultAsync(result, token);
    }

    private async Task ApplyApiResultAsync(AlbumApiUpdateResult result, CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return;

        if (result.PictureDownloaded)
        {
            LoadPicture();
            _messenger.Send(new AlbumUpdateMessage(Album.Id, ActionType.Picture));
        }

        if (result.DataUpdated)
        {
            AlbumDto? refreshedAlbum = await _dataLoader.ReloadAlbumAsync(Album.Id);
            if (refreshedAlbum != null)
            {
                Album = refreshedAlbum;
                UpdateAnniversaryBadge();
                UpdateDominantColor();
            }

            _messenger.Send(new AlbumUpdateMessage(Album.Id, ActionType.Update));
        }
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task EditAlbumAsync()
    {
        AlbumEditResult result = await _editService.EditAlbumAsync(Album);

        if (result.Updated)
        {
            _messenger.Send(new AlbumUpdateMessage(Album.Id, ActionType.Update));
            OnPropertyChanged(nameof(Album));
            NotifyAlbumDerivedProperties();
        }

        if (result.TagsChanged)
            await ApplyTagWriteAsync(result.Outcome!);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ResumeTagWriteAsync()
    {
        AlbumEditResult result = await _editService.ResumeTagWriteAsync(Album);

        if (result.TagsChanged)
            await ApplyTagWriteAsync(result.Outcome!);
    }

    [RelayCommand(CanExecute = nameof(CanExecuteMerge))]
    private async Task MergeWithAsync()
    {
        AlbumTagWriteOutcome? outcome = await _editService.MergeWithAsync(Album);

        if (outcome?.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
            await ApplyTagWriteAsync(outcome);
    }

    private async Task ApplyTagWriteAsync(AlbumTagWriteOutcome outcome)
    {
        CancellationToken token = _navigationCts.Token;
        bool displayedIsMerged = outcome.DeletedAlbumIds.Contains(Album.Id);

        HasPendingTagWrite = outcome.State == EArtistRenameState.Partial;

        _messenger.Send(new AlbumUpdateMessage(outcome.AlbumId, ActionType.Update));

        foreach (long artistId in outcome.UpdatedArtistIds)
            _messenger.Send(new ArtistUpdateMessage(artistId, ActionType.Update));

        foreach (long albumId in outcome.DeletedAlbumIds)
            _messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Delete));

        if (displayedIsMerged)
        {
            _navigationService.NavigateToAlbum(outcome.AlbumId);
            return;
        }

        await ReloadDisplayedAlbumAsync(token);
    }

    [RelayCommand(CanExecute = nameof(CanExecuteReplaceFromRip))]
    private Task ReplaceFromRipAsync()
    {
        CancellationToken token = _navigationCts.Token;

        return _replaceService.ReplaceFromRipAsync(Album, () => ReloadDisplayedAlbumAsync(token));
    }

    /// <summary>Edits the tags of a track, then reloads the rows when its number changed, because the number drives their order and label.</summary>
    /// <param name="track">The row to edit.</param>
    [RelayCommand]
    private async Task EditTrackAsync(TrackViewModel track)
    {
        CancellationToken token = _navigationCts.Token;
        int previousNumber = track.TrackNumber ?? 0;

        await track.EditCommand.ExecuteAsync(null);

        if (token.IsCancellationRequested || (track.TrackNumber ?? 0) == previousNumber)
            return;

        await LoadTracksAsync(Album.Id, token);
    }

    private async Task ReloadDisplayedAlbumAsync(CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return;

        AlbumDto? reloaded = await _dataLoader.ReloadAlbumAsync(Album.Id);

        if (reloaded is null || token.IsCancellationRequested)
            return;

        Album = reloaded;
        UpdateDominantColor();
        UpdateAnniversaryBadge();
        LoadBackrop();

        await LoadTracksAsync(Album.Id, token);

        if (token.IsCancellationRequested)
            return;

        await LoadListeningStatsAsync();
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task SelectPictureAsync()
    {
        CancellationToken token = _navigationCts.Token;

        BitmapImage? newPicture = await _pictureService.SelectAndSavePictureAsync(Album.AlbumPath);

        if (newPicture is null || token.IsCancellationRequested)
            return;

        Album.PictureDominantColor = null;
        await CalculatePictureDominantColorAsync();

        Picture = newPicture;

        _messenger.Send(new AlbumUpdateMessage(Album.Id, ActionType.Picture));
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
        if (string.IsNullOrEmpty(Album.Biography))
            return;

        string? rawLanguage = Windows.Globalization.ApplicationLanguages.Languages.FirstOrDefault();
        string language = LanguageHelpers.NormalizeLanguageCode(rawLanguage, "fr");

        await _dialogService.ShowTextAsync(DisplayName, Album.Biography, showTranslateButton: _appOptions.NovaApiEnabled, language);
    }
}