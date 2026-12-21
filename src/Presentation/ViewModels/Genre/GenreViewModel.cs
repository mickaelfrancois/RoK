using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Player;
using Rok.Application.Randomizer;
using Rok.Services;
using Rok.ViewModels.Album;
using Rok.ViewModels.Artist.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.Genre.Services;
using Rok.ViewModels.Listening.Services;

namespace Rok.ViewModels.Genre;

public partial class GenreViewModel : ObservableObject
{
    private static string FallbackPictureUri => App.Current.Resources["ArtistFallbackPictureUri"] as string ?? "ms-appx:///Assets/artistFallback.png";
    private static BitmapImage FallbackPicture => new(new Uri(FallbackPictureUri));

    private readonly IStringResourceProvider _resourceLoader;
    private readonly IPlayerService _playerService;
    private readonly GenreDataLoader _dataLoader;
    private readonly ILogger<GenreViewModel> _logger;
    private readonly IBackdropLoader _backdropLoader;
    private readonly ArtistPictureService _pictureService;
    private readonly GenreEditService _editService;
    private readonly NavigationService _navigationService;

    private CancellationTokenSource _navigationCts = new();

    private GenreDto _genre = new();

    public RangeObservableCollection<AlbumViewModel> Albums { get; } = [];

    public GenreDto Genre
    {
        get => _genre;
        private set
        {
            if (SetProperty(ref _genre, value))
            {
                OnPropertyChanged(nameof(SubTitle));
                OnPropertyChanged(nameof(IsFavorite));
                OnPropertyChanged(nameof(HeaderSummary));
                OnPropertyChanged(nameof(GenreFavoriteLabel));
            }
        }
    }

    public bool HasNoAlbums => LoadState == DetailLoadState.Loaded && Albums.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotFound))]
    [NotifyPropertyChangedFor(nameof(HasNoAlbums))]
    [NotifyCanExecuteChangedFor(nameof(ListenCommand))]
    [NotifyCanExecuteChangedFor(nameof(GenreFavoriteCommand))]
    [NotifyCanExecuteChangedFor(nameof(SortAlbumsCommand))]
    [NotifyCanExecuteChangedFor(nameof(RenameGenreCommand))]
    [NotifyCanExecuteChangedFor(nameof(MergeGenreCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResumeTagWriteCommand))]
    public partial DetailLoadState LoadState { get; set; } = DetailLoadState.Loading;

    public bool IsNotFound => LoadState == DetailLoadState.NotFound;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPendingTagWrite))]
    public partial bool HasPendingTagWrite { get; set; }

    /// <summary>Gets whether the banner that offers to finish an interrupted tag write is shown.</summary>
    public bool ShowPendingTagWrite => HasPendingTagWrite && _editService.CanEdit;

    private bool IsEntityLoaded => LoadState == DetailLoadState.Loaded;

    public bool IsFavorite
    {
        get => Genre.IsFavorite;
        set => SetProperty(Genre.IsFavorite, value, Genre, (genre, val) => genre.IsFavorite = val);
    }

    [ObservableProperty]
    public partial BitmapImage? Backdrop { get; set; }

    private BitmapImage? _picture = null;
    public BitmapImage Picture
    {
        get
        {
            return _picture ?? FallbackPicture;
        }
        set
        {
            SetProperty(ref _picture, value);
            OnPropertyChanged(nameof(IsPictureAvailable));
        }
    }

    public bool IsPictureAvailable
    {
        get
        {
            return _picture != null && _picture.UriSource != FallbackPicture.UriSource;
        }
    }

    public string SubTitle
    {
        get
        {
            string label = "";
            string separator = "";

            if (Genre.TrackCount > 0)
            {
                label += $"{Genre.TrackCount} ";

                if (Genre.TrackCount > 1)
                    label += _resourceLoader.GetString("tracks");
                else
                    label += _resourceLoader.GetString("track");
                separator = " · ";
            }

            if (Genre.AlbumCount > 0)
            {
                label += $"{separator}{Genre.AlbumCount} ";
                if (Genre.AlbumCount > 1)
                    label += _resourceLoader.GetString("albums");
                else
                    label += _resourceLoader.GetString("album");
                separator = " · ";
            }

            if (Genre.BestofCount > 0)
            {
                label += $"{separator}{Genre.BestofCount} ";
                if (Genre.BestofCount > 1)
                    label += _resourceLoader.GetString("bestOf");
                else
                    label += _resourceLoader.GetString("bestOf");
                separator = " · ";
            }

            if (Genre.LiveCount > 0)
            {
                label += $"{separator}{Genre.LiveCount} ";
                if (Genre.LiveCount > 1)
                    label += _resourceLoader.GetString("live");
                else
                    label += _resourceLoader.GetString("live");
                separator = " · ";
            }

            if (Genre.CompilationCount > 0)
            {
                label += $"{separator}{Genre.CompilationCount} ";
                if (Genre.CompilationCount > 1)
                    label += _resourceLoader.GetString("compilations");
                else
                    label += _resourceLoader.GetString("compilation");
            }

            return label;
        }
    }

    /// <summary>Artist, album and track counts, rendered with the same localized formats as the other headers.</summary>
    public string HeaderSummary
    {
        get
        {
            List<string> parts = [];

            if (Genre.ArtistCount > 0)
                parts.Add(string.Format(CultureInfo.CurrentCulture, _resourceLoader.GetString(Genre.ArtistCount == 1 ? "genreSummaryArtist" : "genreSummaryArtists"), Genre.ArtistCount));

            string albums = AlbumKindSummary.Format(_resourceLoader, Genre.AlbumCount, Genre.BestofCount, Genre.LiveCount, Genre.CompilationCount);

            if (albums.Length > 0)
                parts.Add(albums);

            if (Genre.TrackCount > 0)
                parts.Add(string.Format(CultureInfo.CurrentCulture, _resourceLoader.GetString(Genre.TrackCount == 1 ? "listeningSummaryTrack" : "listeningSummaryTracks"), Genre.TrackCount));

            return string.Join(" · ", parts);
        }
    }

    public string GenreFavoriteLabel => ListeningHeaderLabels.FavoriteToggle(
        Genre.Name, IsFavorite, _resourceLoader.GetString("listeningFavoriteAdd"), _resourceLoader.GetString("listeningFavoriteRemove"));

    public string ListenStats
    {
        get
        {
            string label = "";

            if (Genre.ListenCount > 0)
            {
                label += _resourceLoader.GetString("listenCount") + " "
                                + Genre.ListenCount + " "
                                + _resourceLoader.GetString("listenCountTimes") + ", "
                                + _resourceLoader.GetString("lastListen") + " "
                               + Genre.LastListen?.ToString("g");
            }

            return label;
        }
    }


    public GenreViewModel(IPlayerService playerService,
                          IStringResourceProvider resourceLoader,
                          GenreDataLoader dataLoader,
                          ArtistPictureService pictureService,
                          IBackdropLoader backdropLoader,
                          GenreEditService editService,
                          NavigationService navigationService,
                          ILogger<GenreViewModel> logger)
    {
        _playerService = playerService;
        _dataLoader = dataLoader;
        _pictureService = pictureService;
        _backdropLoader = backdropLoader;
        _resourceLoader = resourceLoader;
        _editService = editService;
        _navigationService = navigationService;
        _logger = logger;
    }


    public async Task LoadDataAsync(long genreId, bool loadAlbums = true, bool loadTracks = true)
    {
        LoadState = DetailLoadState.Loading;

        CancellationToken cancellationToken = InitNavigationCancellation();

        Stopwatch stopwatch = new();
        stopwatch.Start();

        bool genreLoaded = await LoadGenreAsync(genreId);

        if (!genreLoaded || cancellationToken.IsCancellationRequested)
            return;

        bool hasPendingTagWrite = await _editService.HasPendingTagWriteAsync(genreId);

        if (cancellationToken.IsCancellationRequested)
            return;

        HasPendingTagWrite = hasPendingTagWrite;

        await LoadAlbumsAsync(genreId, cancellationToken);

        stopwatch.Stop();

        _logger.LogInformation("Genre {GenreId} loaded in {ElapsedMilliseconds} ms (albums: {LoadAlbums}, tracks: {LoadTracks})",
                                genreId, stopwatch.ElapsedMilliseconds, loadAlbums, loadTracks);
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


    private async Task<bool> LoadGenreAsync(long genreId)
    {
        GenreDto? genre = await _dataLoader.LoadGenreAsync(genreId);

        if (genre == null)
        {
            LoadState = DetailLoadState.NotFound;
            return false;
        }

        Genre = genre;
        LoadState = DetailLoadState.Loaded;

        return true;
    }


    private async Task LoadAlbumsAsync(long genreId, CancellationToken cancellationToken)
    {
        List<AlbumViewModel> albums = await _dataLoader.LoadAlbumsAsync(genreId);

        if (cancellationToken.IsCancellationRequested)
            return;

        Albums.InitWithAddRange(albums);
        OnPropertyChanged(nameof(HasNoAlbums));

        IReadOnlyList<string> rankedArtists = GenreArtistPicker.RankByListens(albums.Select(a => ((string?)a.Album.ArtistName, a.Album.ListenCount)));

        // The most listened artist illustrates the genre; a few runners-up are tried when it has no picture.
        string? artistName = rankedArtists.Take(5).FirstOrDefault(_pictureService.PictureExists) ?? rankedArtists.FirstOrDefault();

        if (artistName is null)
            return;

        LoadPicture(artistName);
        LoadBackdrop(artistName, cancellationToken);
    }


    public void LoadPicture(string artistName)
    {
        Picture = _pictureService.LoadPicture(artistName);
    }


    public void LoadBackdrop(string artistName, CancellationToken cancellationToken = default)
    {
        _backdropLoader.LoadBackdrop(artistName, (BitmapImage? backdropImage) =>
        {
            if (!cancellationToken.IsCancellationRequested)
                Backdrop = backdropImage;
        });
    }


    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ListenAsync()
    {
        IEnumerable<TrackDto> tracks = await _dataLoader.LoadTracksAsync(Genre.Id);

        if (tracks?.Any() == true)
        {
            List<TrackDto> shuffledTracks = tracks.ToList();
            TracksRandomizer.Randomize(shuffledTracks);
            _playerService.LoadPlaylist(shuffledTracks.Take(100).ToList());
        }
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private void SortAlbums(string? sort)
    {
        if (!Enum.TryParse(sort, ignoreCase: true, out GenreAlbumSort parsed) || !Enum.IsDefined(parsed))
            return;

        Albums.InitWithAddRange(GenreAlbumSorter.Sort(Albums.ToList(), album => album.Album, parsed));
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task GenreFavoriteAsync()
    {
        bool newFavoriteState = !Genre.IsFavorite;
        await _editService.UpdateFavoriteAsync(Genre, newFavoriteState);

        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(GenreFavoriteLabel));
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task RenameGenreAsync()
    {
        GenreEditResult? result = await _editService.RenameAsync(Genre);

        if (result is not null)
            await ApplyEditAsync(result);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task MergeGenreAsync()
    {
        GenreEditResult? result = await _editService.MergeWithAsync(Genre);

        if (result is not null)
            await ApplyEditAsync(result);
    }

    [RelayCommand(CanExecute = nameof(IsEntityLoaded))]
    private async Task ResumeTagWriteAsync()
    {
        GenreEditResult? result = await _editService.ResumeTagWriteAsync(Genre);

        if (result is not null)
            await ApplyEditAsync(result);
    }

    private async Task ApplyEditAsync(GenreEditResult result)
    {
        if (result.Kind == EGenreEditKind.Merged)
        {
            _navigationService.NavigateToGenre(result.GenreId);

            return;
        }

        await LoadDataAsync(result.GenreId);
    }
}