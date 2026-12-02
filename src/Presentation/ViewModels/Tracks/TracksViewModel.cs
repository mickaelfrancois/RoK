using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Rok.ViewModels.Albums;
using Rok.ViewModels.Common;
using Rok.ViewModels.Common.Services;
using Rok.ViewModels.Track;
using Rok.ViewModels.Tracks.Interfaces;
using Rok.ViewModels.Tracks.Services;

namespace Rok.ViewModels.Tracks;

public partial class TracksViewModel : ObservableObject, IDisposable
{
    private readonly ILogger<TracksViewModel> _logger;
    private readonly ITrackProvider _trackProvider;
    private readonly ITrackLibraryMonitor _libraryMonitor;
    private readonly TracksSelectionManager _selectionManager;
    private readonly TracksStateManager _stateManager;
    private readonly TracksPlaybackService _playbackService;
    private readonly ListDispatcher _dispatcher = ListDispatcher.ForCurrentThread();
    private bool _stateLoaded = false;
    private bool _libraryUpdated = false;
    private bool _isSnapshot = false;
    private List<TrackViewModel> _filteredTracks = [];

    public RangeObservableCollection<TracksGroupCategoryViewModel> GroupedItems { get; private set; } = [];

    public IReadOnlyList<TrackViewModel> ViewModels => _trackProvider.ViewModels;
    public IReadOnlyList<GenreDto> Genres => _trackProvider.Genres;
    public ObservableCollection<object> Selected => _selectionManager.Selected;
    public IReadOnlyList<TrackViewModel> SelectedItems => _selectionManager.SelectedItems;
    public IReadOnlyList<string> SelectedFilters => _stateManager.SelectedFilters;
    public IReadOnlyList<long> SelectedGenreFilters => _stateManager.SelectedGenreFilters;
    public int SelectedCount => _selectionManager.SelectedCount;
    public bool IsSelectedItems => _selectionManager.IsSelectedItems;

    public int Count => _filteredTracks.Count;
    public bool HasNoData => _filteredTracks.Count == 0;
    public double DurationText => TimeSpan.FromSeconds(_filteredTracks.Sum(track => track.Track.Duration)).TotalHours;

    [ObservableProperty]
    public partial string SearchText { get; set; }
    partial void OnSearchTextChanged(string value) => FilterAndSort();

    [ObservableProperty]
    public partial string FilterByText { get; set; } = string.Empty;

    /// <summary>One chip per active filter, whichever family it comes from.</summary>
    public ObservableCollection<FilterChip> ActiveFilters { get; } = [];
    public bool HasActiveFilters => ActiveFilters.Count > 0;
    public bool HasSeveralFilters => ActiveFilters.Count > 1;

    [ObservableProperty]
    public partial bool IsGroupingEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupById))]
    [NotifyPropertyChangedFor(nameof(GroupByText))]
    public partial string SelectedGroupBy { get; set; } = string.Empty;
    partial void OnSelectedGroupByChanged(string value)
    {
        _stateManager.GroupBy = value;
    }
    public string GroupById => SelectedGroupBy;
    public string GroupByText => _trackProvider.GetGroupByLabel(SelectedGroupBy);


    public TracksViewModel(ITrackProvider trackProvider, ITrackLibraryMonitor libraryMonitor, TracksSelectionManager selectionManager, TracksStateManager stateManager, TracksPlaybackService playbackService, ILogger<TracksViewModel> logger)
    {
        _trackProvider = trackProvider;
        _libraryMonitor = libraryMonitor;
        _selectionManager = selectionManager;
        _stateManager = stateManager;
        _playbackService = playbackService;
        _logger = logger;

        _libraryMonitor.LibraryRefreshed += OnLibraryRefreshed;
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
            _logger.LogError(ex, "Failed to reload tracks after the library scan.");
        }
    }


    public async Task LoadDataAsync(bool forceReload)
    {
        bool mustLoad = _libraryUpdated || forceReload || ViewModels.Count == 0;
        if (!mustLoad)
        {
            _logger.LogInformation("Tracks already loaded, skipping reload.");
            return;
        }

        _libraryUpdated = false;
        _libraryMonitor.ResetUpdateFlags();

        if (!_stateLoaded)
            LoadState();

        await _trackProvider.LoadAsync();

        _stateManager.PruneGenreFilters(Genres.Select(g => g.Id));
        SetFilterLabel();

        using (new PerfLogger(_logger).Parameters("Tracks: FilterAndSort"))
        {
            FilterAndSort();
        }
    }

    public void SetData(List<TrackDto> tracks)
    {
        _isSnapshot = true;
        _trackProvider.SetTracks(tracks);
        FilterAndSort();
    }

    private void SetFilterLabel()
    {
        ActiveFilters.Clear();

        foreach (FilterChip chip in FilterChipBuilder.Build(
                     _stateManager.SelectedFilters, _stateManager.SelectedGenreFilters, [], Genres, _trackProvider.GetFilterLabel))
        {
            ActiveFilters.Add(chip);
        }

        FilterByText = ActiveFilters.Count > 0
            ? ActiveFilters.Count.ToString(CultureInfo.CurrentCulture)
            : _trackProvider.GetFilterLabel("");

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
    private void FilterBy(string filterBy)
    {
        if (string.IsNullOrEmpty(filterBy))
        {
            _stateManager.SelectedFilters.Clear();
            _stateManager.SelectedGenreFilters.Clear();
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
        TrackProviderResult result = _trackProvider.GetProcessedData(_stateManager.GroupBy, _stateManager.SelectedFilters, _stateManager.SelectedGenreFilters);

        _filteredTracks = result.FilteredItems;

        List<TracksGroupCategoryViewModel> groups = result.Groups.ToList();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            _filteredTracks = _filteredTracks
                .Where(a => a.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                            a.ArtistName.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                .ToList();

            groups = groups
                .Select(g => new TracksGroupCategoryViewModel
                {
                    Title = g.Title,
                    Items = g.Items
                        .Where(a => a.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                    a.ArtistName.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                        .ToList()
                })
                .Where(g => g.Items.Count > 0)
                .ToList();
        }

        // Publish the grouping flag before the data: the page refreshes on the collection Reset,
        // which must therefore be the last notification of the pass.
        IsGroupingEnabled = groups.Count > 1 || !string.IsNullOrEmpty(groups.FirstOrDefault()?.Title ?? string.Empty);
        GroupedItems.InitWithAddRange(groups);

        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(HasNoData));
    }

    [RelayCommand]
    private void ListenGroup(TracksGroupCategoryViewModel group)
    {
        List<TrackDto> tracks = group.Items.Select(track => track.Track).ToList();
        _playbackService.PlayTracks(tracks);
    }

    [RelayCommand]
    private void Listen()
    {
        List<TrackDto> tracks = Selected.Count == 0
            ? _filteredTracks.Select(track => track.Track).ToList()
            : SelectedItems.Select(track => track.Track).ToList();

        _playbackService.PlayTracks(tracks);
    }

    private bool disposedValue = false;

    protected virtual void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
            {
                _libraryMonitor.LibraryRefreshed -= OnLibraryRefreshed;
                _libraryMonitor.Dispose();
                _trackProvider.Clear();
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