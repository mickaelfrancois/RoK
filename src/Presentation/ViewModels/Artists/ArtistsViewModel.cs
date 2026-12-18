using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Rok.Application.Services.Grouping;
using Rok.ViewModels.Albums;
using Rok.ViewModels.Artist;
using Rok.ViewModels.Artists.Interfaces;
using Rok.ViewModels.Artists.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.Common.Services;

namespace Rok.ViewModels.Artists;

public partial class ArtistsViewModel : ObservableObject, IDisposable
{
    private readonly ILogger<ArtistsViewModel> _logger;
    private readonly IArtistProvider _artistProvider;
    private readonly IArtistLibraryMonitor _libraryMonitor;
    private readonly TagsProvider _tagsProvider;
    private readonly IAppOptions _appOptions;
    private readonly ArtistsSelectionManager _selectionManager;
    private readonly ArtistsStateManager _stateManager;
    private readonly ArtistsPlaybackService _playbackService;
    private readonly ITelemetryClient _telemetryClient;
    private readonly ListDispatcher _dispatcher = ListDispatcher.ForCurrentThread();
    private bool _stateLoaded = false;
    private bool _libraryUpdated = false;
    private bool _isSnapshot = false;
    private List<ArtistViewModel> _filteredArtists = [];

    public RangeObservableCollection<ArtistsGroupCategoryViewModel> GroupedItems { get; private set; } = [];

    public IReadOnlyList<ArtistViewModel> ViewModels => _artistProvider.ViewModels;
    public IReadOnlyList<GenreDto> Genres => _artistProvider.Genres;
    public IReadOnlyList<string> Tags { get; private set; } = [];
    public ObservableCollection<object> Selected => _selectionManager.Selected;
    public IReadOnlyList<ArtistViewModel> SelectedItems => _selectionManager.SelectedItems;
    public IReadOnlyList<string> SelectedFilters => _stateManager.SelectedFilters;
    public IReadOnlyList<long> SelectedGenreFilters => _stateManager.SelectedGenreFilters;
    public IReadOnlyList<string> SelectedTagFilters => _stateManager.SelectedTagFilters;
    public bool IsSelectedItems => _selectionManager.IsSelectedItems;

    public int Count => _filteredArtists.Count;
    public bool HasNoData => _filteredArtists.Count == 0;
    public double DurationText => TimeSpan.FromSeconds(_filteredArtists.Sum(artist => artist.Artist.TotalDurationSeconds)).TotalHours;

    [ObservableProperty]
    public partial string FilterByText { get; set; } = string.Empty;

    /// <summary>One chip per active filter, whichever family it comes from.</summary>
    public ObservableCollection<FilterChip> ActiveFilters { get; } = [];
    public bool HasActiveFilters => ActiveFilters.Count > 0;
    public bool HasSeveralFilters => ActiveFilters.Count > 1;

    [ObservableProperty]
    public partial bool IsGroupingEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsGridView { get; set; }
    partial void OnIsGridViewChanged(bool value)
    {
        _stateManager.SaveGridView(value);
    }

    [ObservableProperty]
    public partial string SearchText { get; set; }
    partial void OnSearchTextChanged(string value) => FilterAndSort();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupById))]
    [NotifyPropertyChangedFor(nameof(GroupByText))]
    public partial string SelectedGroupBy { get; set; } = string.Empty;
    partial void OnSelectedGroupByChanged(string value)
    {
        _stateManager.GroupBy = value;
    }
    public string GroupById => SelectedGroupBy;
    public string GroupByText => _artistProvider.GetGroupByLabel(SelectedGroupBy);


    public ArtistsViewModel(TagsProvider tagProvider, IArtistProvider artistProvider, IArtistLibraryMonitor libraryMonitor, ArtistsSelectionManager selectionManager, ArtistsStateManager stateManager, ArtistsPlaybackService playbackService, IAppOptions appOptions, ITelemetryClient telemetryClient, ILogger<ArtistsViewModel> logger)
    {
        _tagsProvider = tagProvider;
        _artistProvider = artistProvider;
        _libraryMonitor = libraryMonitor;
        _selectionManager = selectionManager;
        _stateManager = stateManager;
        _playbackService = playbackService;
        _appOptions = appOptions;
        _telemetryClient = telemetryClient;
        _logger = logger;

        IsGridView = _stateManager.GetGridView();
        _libraryMonitor.LibraryChanged += OnLibraryChanged;
        _libraryMonitor.LibraryRefreshed += OnLibraryRefreshed;
    }


    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        _libraryUpdated = true;
        _dispatcher.Enqueue(() => FilterAndSort());
    }

    private void OnLibraryRefreshed(object? sender, EventArgs e)
    {
        if (_isSnapshot)
            return;

        _libraryUpdated = true;
        _dispatcher.Enqueue(async () => await ReloadAfterScanAsync());
    }

    private async Task ReloadAfterScanAsync()
    {
        if (ViewModels.Count == 0)
            return;

        try
        {
            await LoadDataAsync(forceReload: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reload artists after the library scan.");
        }
    }


    public async Task LoadDataAsync(bool forceReload)
    {
        IsGridView = _stateManager.GetGridView();

        Tags = await _tagsProvider.GetTagsAsync();

        bool mustLoad = _libraryUpdated || forceReload || ViewModels.Count == 0;
        if (!mustLoad)
        {
            _logger.LogInformation("Artists already loaded, skipping reload.");
            return;
        }

        _libraryUpdated = false;
        _libraryMonitor.ResetUpdateFlags();

        if (!_stateLoaded)
            LoadState();

        await _artistProvider.LoadAsync(_appOptions.HideArtistsWithoutAlbum);

        _stateManager.PruneGenreFilters(Genres.Select(g => g.Id));
        _stateManager.PruneTagFilters(Tags);
        SetFilterLabel();

        FilterAndSort();
    }

    public void SetData(List<ArtistDto> artists)
    {
        _isSnapshot = true;
        _artistProvider.SetArtists(artists);
        FilterAndSort();
    }

    private void SetFilterLabel()
    {
        ActiveFilters.Clear();

        foreach (FilterChip chip in FilterChipBuilder.Build(
                     _stateManager.SelectedFilters, _stateManager.SelectedGenreFilters, _stateManager.SelectedTagFilters, Genres, _artistProvider.GetFilterLabel))
        {
            ActiveFilters.Add(chip);
        }

        FilterByText = ActiveFilters.Count > 0
            ? ActiveFilters.Count.ToString(CultureInfo.CurrentCulture)
            : _artistProvider.GetFilterLabel("");

        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(HasSeveralFilters));
    }

    private void LoadState()
    {
        _stateLoaded = true;
        _stateManager.Load();
        SelectedGroupBy = _stateManager.GroupBy;

        SetFilterLabel();
    }

    public void SaveState()
    {
        _stateManager.Save();
    }



    [RelayCommand]
    private void ToggleDisplayMode()
    {
        IsGridView = !IsGridView;
    }

    [RelayCommand]
    private void FilterBy(string filterBy)
    {
        if (string.IsNullOrEmpty(filterBy))
        {
            _stateManager.SelectedFilters.Clear();
            _stateManager.SelectedGenreFilters.Clear();
            _stateManager.SelectedTagFilters.Clear();
        }
        else if (_stateManager.SelectedFilters.Contains(filterBy))
            _stateManager.SelectedFilters.Remove(filterBy);
        else
            _stateManager.SelectedFilters.Add(filterBy);

        SetFilterLabel();
        FilterAndSort();
    }

    [RelayCommand]
    private void FilterByGenre(long? id)
    {
        if (id == null)
            _stateManager.SelectedGenreFilters.Clear();
        else if (_stateManager.SelectedGenreFilters.Contains(id.Value))
            _stateManager.SelectedGenreFilters.Remove(id.Value);
        else
            _stateManager.SelectedGenreFilters.Add(id.Value);

        SetFilterLabel();
        FilterAndSort();
    }

    [RelayCommand]
    private void FilterByTag(string tag)
    {
        if (string.IsNullOrEmpty(tag))
            _stateManager.SelectedTagFilters.Clear();
        else if (_stateManager.SelectedTagFilters.Contains(tag))
            _stateManager.SelectedTagFilters.Remove(tag);
        else
            _stateManager.SelectedTagFilters.Add(tag);

        SetFilterLabel();
        FilterAndSort();
    }

    [RelayCommand]
    private void RemoveFilter(FilterChip chip)
    {
        switch (chip.Kind)
        {
            case FilterKind.List:
                FilterBy(chip.Value);
                break;
            case FilterKind.Genre:
                FilterByGenre(long.Parse(chip.Value, CultureInfo.InvariantCulture));
                break;
            case FilterKind.Tag:
                FilterByTag(chip.Value);
                break;
        }
    }

    [RelayCommand]
    private void GroupBy(string groupBy)
    {
        SelectedGroupBy = groupBy;
        FilterAndSort();
    }

    [RelayCommand]
    private void FilterAndSort()
    {
        ArtistProviderResult result = _artistProvider.GetProcessedData(_stateManager.GroupBy, _stateManager.SelectedFilters, _stateManager.SelectedGenreFilters, _stateManager.SelectedTagFilters);

        _filteredArtists = result.FilteredItems;
        List<ArtistsGroupCategoryViewModel> groups = result.Groups.ToList();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            _filteredArtists = _filteredArtists
                .Where(a => a.Artist.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                            a.Artist.GenreName.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                .ToList();

            groups = groups
                .Select(g => new ArtistsGroupCategoryViewModel
                {
                    Title = g.Title,
                    Items = g.Items
                        .Where(a => a.Artist.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                    a.Artist.GenreName.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                        .ToList()
                })
                .Where(g => g.Items.Count > 0)
                .ToList();
        }

        ApplyNewBadge();

        // Publish the grouping flag before the data: the page refreshes on the collection Reset,
        // which must therefore be the last notification of the pass.
        IsGroupingEnabled = groups.Count > 1 || !string.IsNullOrEmpty(groups.FirstOrDefault()?.Title ?? string.Empty);
        GroupedItems.InitWithAddRange(groups);

        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(HasNoData));
    }

    private void ApplyNewBadge()
    {
        bool allNew = _filteredArtists.Count > 0 && _filteredArtists.All(a => a.IsNew);
        bool groupedByAddDate = SelectedGroupBy == GroupingConstants.CreatDate;

        foreach (ArtistViewModel viewModel in _filteredArtists)
            viewModel.ShowNewBadge = viewModel.IsNew && !allNew && !groupedByAddDate;
    }

    [RelayCommand]
    private Task ListenGroupAsync(ArtistsGroupCategoryViewModel group)
    {
        List<long> artistIds = group.Items.Select(artist => artist.Artist.Id).ToList();
        return _playbackService.PlayArtistsAsync(artistIds);
    }

    [RelayCommand]
    private Task ListenAsync()
    {
        List<long> artistIds = Selected.Count == 0
            ? _filteredArtists.Select(artist => artist.Artist.Id).ToList()
            : SelectedItems.Select(artist => artist.Artist.Id).ToList();

        return _playbackService.PlayArtistsAsync(artistIds);
    }

    [RelayCommand]
    private async Task SurpriseMeAsync()
    {
        IReadOnlyList<ArtistViewModel> pool = Selected.Count == 0
            ? _filteredArtists
            : SelectedItems;

        if (pool.Count == 0)
            return;

        _ = _telemetryClient.CaptureEventAsync("Event", "SurpriseMe", new Dictionary<string, object> { ["source"] = "Artists" });

        long randomArtistId = pool[Random.Shared.Next(pool.Count)].Artist.Id;
        await _playbackService.PlayArtistsAsync([randomArtistId]);
    }



    private bool disposedValue = false;

    protected virtual void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
            {
                _libraryMonitor.LibraryChanged -= OnLibraryChanged;
                _libraryMonitor.LibraryRefreshed -= OnLibraryRefreshed;
                _libraryMonitor.Dispose();
                _artistProvider.Clear();
            }

            disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}