using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Options;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Options;
using Rok.ViewModels.Albums;
using AsyncRelayCommand = CommunityToolkit.Mvvm.Input.AsyncRelayCommand;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>
/// Drives the library health tab. The analysis runs off the UI thread and can be cancelled; every
/// collection and property the view binds to is only changed through the UI dispatcher.
/// </summary>
public sealed partial class LibraryHealthViewModel : ObservableObject
{
    private readonly IMediator _mediator;
    private readonly ILibraryHealthActions _actions;
    private readonly LibraryHealthTexts _texts;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LibraryHealthViewModel> _logger;
    private readonly bool _replaceEnabled;
    private readonly ListDispatcher _dispatcher = ListDispatcher.ForCurrentThread();
    private readonly HealthChoiceItem[] _cards;
    private readonly HealthChoiceItem[] _tagPills;
    private readonly HealthChoiceItem[] _artistPills;
    private readonly HealthChoiceItem[] _consistencyPills;
    private readonly HealthChoiceItem[] _qualityPills;
    private CancellationTokenSource? _cts;
    private int _generation;
    private LibraryHealthReport? _report;
    private List<DuplicateGroupItem> _duplicates = [];
    private List<IncompleteTagRowItem> _incompleteTags = [];
    private List<ConsistencyIssueItem> _consistencyIssues = [];
    private List<LowQualityAlbumItem> _lowQualityAlbums = [];
    private List<MissingCoverItem> _missingCovers = [];
    private List<ArtistWithoutPhotoItem> _artistsWithoutPhoto = [];
    private List<ArtistNameGroupItem> _artistNameGroups = [];

    /// <summary>Creates the view model.</summary>
    /// <param name="mediator">Sends the analysis request.</param>
    /// <param name="actions">The actions of the rows.</param>
    /// <param name="resources">Gives the resource strings.</param>
    /// <param name="timeProvider">Gives the current time.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="features">The switches that keep a feature hidden.</param>
    public LibraryHealthViewModel(IMediator mediator, ILibraryHealthActions actions, IStringResourceProvider resources, TimeProvider timeProvider, ILogger<LibraryHealthViewModel> logger, IOptions<FeatureOptions> features)
    {
        _replaceEnabled = features.Value.ReplaceAlbumFromRip;
        _mediator = mediator;
        _actions = actions;
        _texts = new LibraryHealthTexts(resources);
        _timeProvider = timeProvider;
        _logger = logger;

        AnalyzeCommand = new AsyncRelayCommand(AnalyzeAsync, () => !IsBusy);

        _cards =
        [
            new HealthChoiceItem(() => SelectedSection = ELibraryHealthSection.Duplicates),
            new HealthChoiceItem(() => SelectedSection = ELibraryHealthSection.Quality),
            new HealthChoiceItem(() => SelectedSection = ELibraryHealthSection.Covers),
            new HealthChoiceItem(() => SelectedSection = ELibraryHealthSection.Tags),
            new HealthChoiceItem(() => SelectedSection = ELibraryHealthSection.Artists),
            new HealthChoiceItem(() => SelectedSection = ELibraryHealthSection.Consistency)
        ];
        _tagPills =
        [
            new HealthChoiceItem(() => TagFilter = EIncompleteTagKind.MissingTrackNumber),
            new HealthChoiceItem(() => TagFilter = EIncompleteTagKind.MissingAlbumYear),
            new HealthChoiceItem(() => TagFilter = EIncompleteTagKind.MissingGenre)
        ];
        _artistPills =
        [
            new HealthChoiceItem(() => ArtistFilter = EArtistFilter.Names),
            new HealthChoiceItem(() => ArtistFilter = EArtistFilter.Photo)
        ];
        _consistencyPills =
        [
            new HealthChoiceItem(() => ConsistencyFilter = EConsistencyFilter.Folders),
            new HealthChoiceItem(() => ConsistencyFilter = EConsistencyFilter.TrackCounts),
            new HealthChoiceItem(() => ConsistencyFilter = EConsistencyFilter.Playlists),
            new HealthChoiceItem(() => ConsistencyFilter = EConsistencyFilter.MissingFiles)
        ];
        _qualityPills =
        [
            new HealthChoiceItem(() => ToggleQualityFilter(EQualityIssueKind.Low)),
            new HealthChoiceItem(() => ToggleQualityFilter(EQualityIssueKind.Medium)),
            new HealthChoiceItem(() => ToggleQualityFilter(EQualityIssueKind.SuspectLossless))
        ];

        FixAllCommand = new AsyncRelayCommand(FixAllAsync, () => PendingIssues().Count > 0);
        EnableTagWritingCommand = new AsyncRelayCommand(EnableTagWritingAsync);

        RefreshChoices();
        UpdateView();
    }

    /// <summary>Gets the command that runs the analysis; disabled while one runs.</summary>
    public IAsyncRelayCommand AnalyzeCommand { get; }

    /// <summary>Gets the command that fixes every issue of the chosen consistency pill.</summary>
    public IAsyncRelayCommand FixAllCommand { get; }

    /// <summary>Gets the command that turns on tag writing, after a confirmation, so artists can be merged.</summary>
    public IAsyncRelayCommand EnableTagWritingCommand { get; }

    /// <summary>Gets the six summary cards: duplicates, quality, missing covers, incomplete tags, artists, consistency.</summary>
    public IReadOnlyList<HealthChoiceItem> Cards => _cards;

    /// <summary>Gets the pills of the quality section: each one keeps a single kind in the list, a second click shows every kind again.</summary>
    public IReadOnlyList<HealthChoiceItem> QualityPills => _qualityPills;

    /// <summary>Gets the low quality albums of every kind, or of the chosen pill, ordered by kind.</summary>
    public RangeObservableCollection<LowQualityAlbumItem> CurrentLowQualityAlbums { get; } = [];

    /// <summary>Gets whether the quality section is shown.</summary>
    public bool ShowQuality => SelectedSection == ELibraryHealthSection.Quality;

    /// <summary>Gets the pills of the tags section.</summary>
    public IReadOnlyList<HealthChoiceItem> TagPills => _tagPills;

    /// <summary>Gets the pills of the artists section.</summary>
    public IReadOnlyList<HealthChoiceItem> ArtistPills => _artistPills;

    /// <summary>Gets the pills of the consistency section.</summary>
    public IReadOnlyList<HealthChoiceItem> ConsistencyPills => _consistencyPills;

    /// <summary>Gets the duplicate groups of the chosen pill.</summary>
    public RangeObservableCollection<DuplicateGroupItem> CurrentDuplicates { get; } = [];

    /// <summary>Gets the albums without cover.</summary>
    public RangeObservableCollection<MissingCoverItem> MissingCovers { get; } = [];

    /// <summary>Gets the incomplete tag rows of the chosen pill.</summary>
    public RangeObservableCollection<IncompleteTagRowItem> CurrentIncompleteTags { get; } = [];

    /// <summary>Gets the artists with albums but without photo.</summary>
    public RangeObservableCollection<ArtistWithoutPhotoItem> ArtistsWithoutPhoto { get; } = [];

    /// <summary>Gets the groups of close artist names.</summary>
    public RangeObservableCollection<ArtistNameGroupItem> ArtistNameGroups { get; } = [];

    /// <summary>Gets the consistency issues of the chosen pill.</summary>
    public RangeObservableCollection<ConsistencyIssueItem> CurrentConsistencyIssues { get; } = [];

    /// <summary>Gets whether the merge of artists is available.</summary>
    public bool CanMerge => _actions.CanMerge;

    /// <summary>Gets whether the duplicates section is shown.</summary>
    public bool ShowDuplicates => SelectedSection == ELibraryHealthSection.Duplicates;

    /// <summary>Gets whether the covers section is shown.</summary>
    public bool ShowCovers => SelectedSection == ELibraryHealthSection.Covers;

    /// <summary>Gets whether the tags section is shown.</summary>
    public bool ShowTags => SelectedSection == ELibraryHealthSection.Tags;

    /// <summary>Gets whether the artists section is shown.</summary>
    public bool ShowArtists => SelectedSection == ELibraryHealthSection.Artists;

    /// <summary>Gets whether the consistency section is shown.</summary>
    public bool ShowConsistency => SelectedSection == ELibraryHealthSection.Consistency;

    /// <summary>Gets whether the close names list is shown.</summary>
    public bool ShowArtistNames => ShowArtists && ArtistFilter == EArtistFilter.Names;

    /// <summary>Gets whether the notice explaining why merging is unavailable is shown.</summary>
    public bool ShowMergeDisabled => ShowArtistNames && !CanMerge;

    /// <summary>Gets why merging is unavailable.</summary>
    public string MergeDisabledText => _texts.Get(LibraryHealthTextKeys.MergeDisabled);

    /// <summary>Gets whether the artists without photo list is shown.</summary>
    public bool ShowArtistPhotos => ShowArtists && ArtistFilter == EArtistFilter.Photo;

    /// <summary>Gets whether the list on screen has nothing to report. False until an analysis finished.</summary>
    public bool IsEmpty => _report is not null && CountOfVisibleList() == 0;

    /// <summary>Gets the title of the empty state: "nothing to report", or "no result" when the search emptied the list.</summary>
    public string EmptyTitle => _texts.Get(HasSearch ? LibraryHealthTextKeys.EmptySearchTitle : LibraryHealthTextKeys.EmptyTitle);

    /// <summary>Gets the glyph of the empty state: a check mark, or a magnifier when the search emptied the list.</summary>
    public string EmptyGlyph => HasSearch ? "" : "";

    /// <summary>Gets whether the count of the search is shown, that is while a search filters the list.</summary>
    public bool ShowSearchCount => HasSearch && _report is not null;

    /// <summary>Gets the count of the search, for example "12 of 48": the rows shown and the rows of the list without the search.</summary>
    public string SearchCountText => _texts.Format(
        LibraryHealthTextKeys.SearchCount,
        LibraryHealthTexts.Number(CountOfVisibleList()),
        LibraryHealthTexts.Number(TotalOfVisibleList()));

    /// <summary>Gets the sentence of the empty state of the list on screen; it names the search text when one filters the list.</summary>
    public string EmptyText => HasSearch ? _texts.Format(LibraryHealthTextKeys.EmptySearch, Search) : _texts.Get(EmptyKey());

    /// <summary>Gets the help text of the list on screen.</summary>
    public string HelpText => HelpOfVisibleList();

    /// <summary>Gets the message shown when the analysis failed.</summary>
    public string ErrorText => _texts.Get(LibraryHealthTextKeys.Error);

    [ObservableProperty]
    public partial ELibraryHealthSection SelectedSection { get; set; } = ELibraryHealthSection.Duplicates;

    [ObservableProperty]
    public partial EIncompleteTagKind TagFilter { get; set; } = EIncompleteTagKind.MissingTrackNumber;

    [ObservableProperty]
    public partial EArtistFilter ArtistFilter { get; set; } = EArtistFilter.Names;

    [ObservableProperty]
    public partial EConsistencyFilter ConsistencyFilter { get; set; } = EConsistencyFilter.Folders;

    /// <summary>Gets or sets the kind of quality issue the list keeps; null keeps every kind.</summary>
    [ObservableProperty]
    public partial EQualityIssueKind? QualityFilter { get; set; }

    /// <summary>Gets or sets the text that filters every list; the counts of the cards and pills ignore it.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    public partial string LastRunText { get; set; } = string.Empty;

    partial void OnIsBusyChanged(bool value) => AnalyzeCommand.NotifyCanExecuteChanged();

    partial void OnSearchTextChanged(string value)
    {
        ApplyFilters();
        UpdateView();
    }

    partial void OnSelectedSectionChanged(ELibraryHealthSection value) => UpdateView();

    partial void OnTagFilterChanged(EIncompleteTagKind value)
    {
        ApplyTagFilter();
        UpdateView();
    }

    partial void OnArtistFilterChanged(EArtistFilter value) => UpdateView();

    partial void OnConsistencyFilterChanged(EConsistencyFilter value)
    {
        ApplyConsistencyFilter();
        UpdateView();
    }

    partial void OnQualityFilterChanged(EQualityIssueKind? value)
    {
        ApplyQualityFilter();
        UpdateView();
    }

    /// <summary>Captures the section and the pills on screen.</summary>
    /// <returns>The state; its first visible index is left to the view.</returns>
    public LibraryHealthViewState CaptureState()
    {
        return new LibraryHealthViewState(SelectedSection, TagFilter, ArtistFilter, ConsistencyFilter, QualityFilter, SearchText: SearchText);
    }

    /// <summary>Brings back the section and the pills of a captured state; the lists follow once the analysis ends.</summary>
    /// <param name="state">The captured state.</param>
    public void RestoreState(LibraryHealthViewState state)
    {
        TagFilter = state.TagFilter;
        ArtistFilter = state.ArtistFilter;
        ConsistencyFilter = state.ConsistencyFilter;
        QualityFilter = state.QualityFilter;
        SearchText = state.SearchText;
        SelectedSection = state.Section;
    }

    /// <summary>Runs the analysis. A run still pending is superseded: its result is dropped.</summary>
    /// <returns>A task that ends once the result was applied, dropped or failed.</returns>
    public async Task AnalyzeAsync()
    {
        var cts = new CancellationTokenSource();
        var generation = ++_generation;

        CancelQuietly(Interlocked.Exchange(ref _cts, cts));

        IsBusy = true;
        HasError = false;

        try
        {
            var token = cts.Token;
            var report = await Task.Run(() => _mediator.Send(new GetLibraryHealthRequest(), token), token).ConfigureAwait(false);

            _dispatcher.Enqueue(() => ApplyReport(report, generation));
        }
        catch (OperationCanceledException)
        {
            _dispatcher.Enqueue(() => EndRun(generation, false));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Library health analysis failed");
            _dispatcher.Enqueue(() => EndRun(generation, true));
        }
        finally
        {
            Interlocked.CompareExchange(ref _cts, null, cts);
            cts.Dispose();
        }
    }

    /// <summary>Cancels the analysis in progress; its result is never applied. Called when the page is left.</summary>
    public void Cancel()
    {
        _generation++;
        CancelQuietly(Interlocked.Exchange(ref _cts, null));
        IsBusy = false;
    }

    private static void CancelQuietly(CancellationTokenSource? source)
    {
        try
        {
            source?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>Recomputes the "last analysis" line, so the elapsed time stays current.</summary>
    public void RefreshLastRunText()
    {
        if (_report is not null)
            LastRunText = _texts.LastRun(_report, _timeProvider.GetUtcNow());
    }

    private void ApplyReport(LibraryHealthReport report, int generation)
    {
        if (generation != _generation)
            return;

        _report = report;
        _duplicates = [.. report.Duplicates.Select(group => new DuplicateGroupItem(group, _texts, _actions))];
        _incompleteTags = [.. report.IncompleteTags.Select(item => new IncompleteTagRowItem(item, _texts, _actions))];

        _missingCovers = [.. report.MissingCovers.Select(album => new MissingCoverItem(album, _texts, _actions, OnPictureSaved))];
        _artistsWithoutPhoto = [.. report.ArtistsWithoutPhoto.Select(artist => new ArtistWithoutPhotoItem(artist, _texts, _actions, OnPictureSaved))];
        _artistNameGroups = [.. report.ArtistNameGroups.Select(group => new ArtistNameGroupItem(group, _texts, _actions, AnalyzeAsync))];
        _consistencyIssues =
        [
            .. report.MovedAlbumFolders.Select(folder => ConsistencyIssueItem.ForMovedFolder(folder, _texts, _actions, OnIssueFixed)),
            .. report.TrackCountMismatches.Select(mismatch => ConsistencyIssueItem.ForTrackCount(mismatch, _texts, _actions, OnIssueFixed)),
            .. report.PlaylistsWithMissingTracks.Select(playlist => ConsistencyIssueItem.ForPlaylist(playlist, _texts, _actions, OnIssueFixed)),
            .. report.MissingTrackFiles.Select(file => ConsistencyIssueItem.ForMissingFile(file, _texts, _actions, OnIssueFixed, AnalyzeAsync))
        ];
        _lowQualityAlbums = [.. report.LowQualityAlbums.OrderBy(album => album.Kind).Select(album => new LowQualityAlbumItem(album, _texts, _actions, AnalyzeAsync, _replaceEnabled))];
        ApplyFilters();

        IsBusy = false;
        RefreshLastRunText();
        RefreshChoices();
        UpdateView();
    }

    private void EndRun(int generation, bool failed)
    {
        if (generation != _generation)
            return;

        IsBusy = false;
        HasError = failed;
    }

    private string Search => SearchText.Trim();

    private bool HasSearch => Search.Length > 0;

    private void ApplyFilters()
    {
        var search = Search;

        CurrentDuplicates.InitWithAddRange(_duplicates.Where(group => search.Length == 0 || group.Matches(search)));
        MissingCovers.InitWithAddRange(_missingCovers.Where(item => search.Length == 0 || item.Matches(search)));
        ArtistsWithoutPhoto.InitWithAddRange(_artistsWithoutPhoto.Where(item => search.Length == 0 || item.Matches(search)));
        ArtistNameGroups.InitWithAddRange(_artistNameGroups.Where(group => search.Length == 0 || group.Matches(search)));
        ApplyTagFilter();
        ApplyConsistencyFilter();
        ApplyQualityFilter();
    }

    private void ApplyTagFilter()
    {
        var search = Search;

        CurrentIncompleteTags.InitWithAddRange(_incompleteTags.Where(row => row.Kind == TagFilter && (search.Length == 0 || row.Matches(search))));
    }

    /// <summary>
    /// Asks for a confirmation, turns on tag writing, then runs the analysis again so the merge buttons are enabled.
    /// </summary>
    /// <returns>A task that ends once the analysis ran, or at once when the user cancelled.</returns>
    public async Task EnableTagWritingAsync()
    {
        var confirmed = await _actions.ConfirmAsync(
            _texts.Get(LibraryHealthTextKeys.EnableTagWritingTitle),
            _texts.Get(LibraryHealthTextKeys.EnableTagWritingText),
            _texts.Get(LibraryHealthTextKeys.EnableTagWritingConfirm),
            _texts.Get(LibraryHealthTextKeys.CancelButton));

        if (!confirmed)
            return;

        await _actions.EnableTagWritingAsync();

        OnPropertyChanged(nameof(CanMerge));
        OnPropertyChanged(nameof(ShowMergeDisabled));

        await AnalyzeAsync();
    }

    private void ApplyConsistencyFilter()
    {
        var search = Search;

        CurrentConsistencyIssues.InitWithAddRange(_consistencyIssues.Where(issue => issue.Kind == ConsistencyFilter && (search.Length == 0 || issue.Matches(search))));
    }

    private void ApplyQualityFilter()
    {
        var search = Search;

        CurrentLowQualityAlbums.InitWithAddRange(_lowQualityAlbums.Where(album => (QualityFilter is null || album.Kind == QualityFilter) && (search.Length == 0 || album.Matches(search))));
    }

    private void ToggleQualityFilter(EQualityIssueKind kind)
    {
        QualityFilter = QualityFilter == kind ? null : kind;
    }

    private int CountQuality(EQualityIssueKind kind) => _lowQualityAlbums.Count(album => album.Kind == kind);

    private void OnPictureSaved()
    {
        RefreshChoices();
        UpdateView();
    }

    private void OnIssueFixed()
    {
        RefreshChoices();
        UpdateView();
    }

    private List<ConsistencyIssueItem> PendingIssues()
    {
        return [.. CurrentConsistencyIssues.Where(issue => issue.CanFix && !issue.IsFixed)];
    }

    private int CountIssues(EConsistencyFilter kind) => _consistencyIssues.Count(issue => issue.Kind == kind && !issue.IsFixed);

    /// <summary>
    /// Fixes every pending issue of the chosen pill. Folders are moved one by one; the other kinds are sent in one
    /// request. Removing tracks asks for a confirmation first.
    /// </summary>
    /// <returns>A task that ends once every outcome is shown.</returns>
    public async Task FixAllAsync()
    {
        var pending = PendingIssues();

        if (pending.Count == 0)
            return;

        if (ConsistencyFilter == EConsistencyFilter.Folders)
        {
            foreach (var issue in pending)
                await issue.FixCommand.ExecuteAsync(null);

            return;
        }

        List<long> ids = [.. pending.Select(issue => issue.Id)];

        bool? outcome = ConsistencyFilter switch
        {
            EConsistencyFilter.TrackCounts => await _actions.RecountAlbumTracksAsync(ids),
            EConsistencyFilter.Playlists => await _actions.RemoveMissingPlaylistEntriesAsync(ids),
            _ => await ConsistencyIssueItem.RemoveTracksAsync(ids, _texts, _actions, AnalyzeAsync)
        };

        foreach (var issue in pending)
            issue.ShowOutcome(outcome);
    }

    private int CountTags(EIncompleteTagKind kind) => _incompleteTags.Count(row => row.Kind == kind);

    private void RefreshChoices()
    {
        var numbers = CountTags(EIncompleteTagKind.MissingTrackNumber);
        var years = CountTags(EIncompleteTagKind.MissingAlbumYear);
        var genres = CountTags(EIncompleteTagKind.MissingGenre);
        var probable = _artistNameGroups.Count(group => group.IsProbable);
        var toCheck = _artistNameGroups.Count - probable;
        var number = LibraryHealthTexts.Number;
        var covers = _missingCovers.Count(item => !item.HasPicture);
        var photos = _artistsWithoutPhoto.Count(item => !item.HasPicture);
        var folders = CountIssues(EConsistencyFilter.Folders);
        var trackCounts = CountIssues(EConsistencyFilter.TrackCounts);
        var playlists = CountIssues(EConsistencyFilter.Playlists);
        var missingFiles = CountIssues(EConsistencyFilter.MissingFiles);
        var lowQuality = CountQuality(EQualityIssueKind.Low);
        var mediumQuality = CountQuality(EQualityIssueKind.Medium);
        var suspectLossless = CountQuality(EQualityIssueKind.SuspectLossless);

        SetChoice(_cards[0], _texts.Get(LibraryHealthTextKeys.CardDuplicates), number(_duplicates.Count), _texts.Get(LibraryHealthTextKeys.CardDuplicatesHint));
        SetChoice(_cards[1], _texts.Get(LibraryHealthTextKeys.CardQuality), number(lowQuality), _texts.Format(LibraryHealthTextKeys.CardQualityHint, number(mediumQuality), number(suspectLossless)));
        SetChoice(_cards[2], _texts.Get(LibraryHealthTextKeys.CardCovers), number(covers), _texts.Get(LibraryHealthTextKeys.CardCoversHint));
        SetChoice(_cards[3], _texts.Get(LibraryHealthTextKeys.CardTags), number(numbers + years + genres), _texts.Format(LibraryHealthTextKeys.CardTagsHint, number(numbers), number(years), number(genres)));
        SetChoice(_cards[4], _texts.Get(LibraryHealthTextKeys.CardArtists), number(photos + _artistNameGroups.Count), _texts.Format(LibraryHealthTextKeys.CardArtistsHint, number(photos), number(_artistNameGroups.Count)));

        SetChoice(_cards[5], _texts.Get(LibraryHealthTextKeys.CardConsistency), number(folders + trackCounts + playlists + missingFiles), _texts.Get(LibraryHealthTextKeys.CardConsistencyHint));

        SetPill(_qualityPills[0], _texts.Format(LibraryHealthTextKeys.PillQualityLow, number(lowQuality)), number(lowQuality));
        SetPill(_qualityPills[1], _texts.Format(LibraryHealthTextKeys.PillQualityMedium, number(mediumQuality)), number(mediumQuality));
        SetPill(_qualityPills[2], _texts.Format(LibraryHealthTextKeys.PillQualitySuspect, number(suspectLossless)), number(suspectLossless));

        SetPill(_tagPills[0], _texts.Format(LibraryHealthTextKeys.PillNumber, number(numbers)), number(numbers));
        SetPill(_tagPills[1], _texts.Format(LibraryHealthTextKeys.PillYear, number(years)), number(years));
        SetPill(_tagPills[2], _texts.Format(LibraryHealthTextKeys.PillGenre, number(genres)), number(genres));
        SetPill(_artistPills[0], _texts.Format(LibraryHealthTextKeys.PillNames, number(probable), number(toCheck)), number(_artistNameGroups.Count));
        SetPill(_artistPills[1], _texts.Format(LibraryHealthTextKeys.PillPhoto, number(photos)), number(photos));
        SetPill(_consistencyPills[0], _texts.Format(LibraryHealthTextKeys.PillFolders, number(folders)), number(folders));
        SetPill(_consistencyPills[1], _texts.Format(LibraryHealthTextKeys.PillTrackCounts, number(trackCounts)), number(trackCounts));
        SetPill(_consistencyPills[2], _texts.Format(LibraryHealthTextKeys.PillPlaylists, number(playlists)), number(playlists));
        SetPill(_consistencyPills[3], _texts.Format(LibraryHealthTextKeys.PillMissingFiles, number(missingFiles)), number(missingFiles));
    }

    private static void SetChoice(HealthChoiceItem item, string label, string count, string hint)
    {
        item.Label = label;
        item.Count = count;
        item.Hint = hint;
    }

    private static void SetPill(HealthChoiceItem item, string label, string count)
    {
        item.Label = label;
        item.Count = count;
    }

    private void UpdateView()
    {
        for (var index = 0; index < _cards.Length; index++)
            _cards[index].IsSelected = index == (int)SelectedSection;

        _tagPills[0].IsSelected = TagFilter == EIncompleteTagKind.MissingTrackNumber;
        _tagPills[1].IsSelected = TagFilter == EIncompleteTagKind.MissingAlbumYear;
        _tagPills[2].IsSelected = TagFilter == EIncompleteTagKind.MissingGenre;
        _artistPills[0].IsSelected = ArtistFilter == EArtistFilter.Names;
        _artistPills[1].IsSelected = ArtistFilter == EArtistFilter.Photo;

        for (var index = 0; index < _consistencyPills.Length; index++)
            _consistencyPills[index].IsSelected = index == (int)ConsistencyFilter;

        for (var index = 0; index < _qualityPills.Length; index++)
            _qualityPills[index].IsSelected = QualityFilter == (EQualityIssueKind)index;

        FixAllCommand.NotifyCanExecuteChanged();

        OnPropertyChanged(nameof(ShowDuplicates));
        OnPropertyChanged(nameof(ShowQuality));
        OnPropertyChanged(nameof(ShowCovers));
        OnPropertyChanged(nameof(ShowTags));
        OnPropertyChanged(nameof(ShowArtists));
        OnPropertyChanged(nameof(ShowConsistency));
        OnPropertyChanged(nameof(ShowArtistNames));
        OnPropertyChanged(nameof(ShowArtistPhotos));
        OnPropertyChanged(nameof(ShowMergeDisabled));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyGlyph));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(ShowSearchCount));
        OnPropertyChanged(nameof(SearchCountText));
        OnPropertyChanged(nameof(HelpText));
    }

    private int CountOfVisibleList()
    {
        return SelectedSection switch
        {
            ELibraryHealthSection.Duplicates => CurrentDuplicates.Count,
            ELibraryHealthSection.Quality => CurrentLowQualityAlbums.Count,
            ELibraryHealthSection.Covers => MissingCovers.Count,
            ELibraryHealthSection.Tags => CurrentIncompleteTags.Count,
            ELibraryHealthSection.Consistency => CurrentConsistencyIssues.Count,
            _ => ArtistFilter == EArtistFilter.Names ? ArtistNameGroups.Count : ArtistsWithoutPhoto.Count
        };
    }

    private int TotalOfVisibleList()
    {
        return SelectedSection switch
        {
            ELibraryHealthSection.Duplicates => _duplicates.Count,
            ELibraryHealthSection.Quality => QualityFilter is { } kind ? CountQuality(kind) : _lowQualityAlbums.Count,
            ELibraryHealthSection.Covers => _missingCovers.Count,
            ELibraryHealthSection.Tags => CountTags(TagFilter),
            ELibraryHealthSection.Consistency => _consistencyIssues.Count(issue => issue.Kind == ConsistencyFilter),
            _ => ArtistFilter == EArtistFilter.Names ? _artistNameGroups.Count : _artistsWithoutPhoto.Count
        };
    }

    private string EmptyKey()
    {
        return SelectedSection switch
        {
            ELibraryHealthSection.Duplicates => LibraryHealthTextKeys.EmptyDuplicates,
            ELibraryHealthSection.Quality => QualityFilter switch
            {
                null => LibraryHealthTextKeys.EmptyQualityAll,
                EQualityIssueKind.Low => LibraryHealthTextKeys.EmptyQualityLow,
                EQualityIssueKind.Medium => LibraryHealthTextKeys.EmptyQualityMedium,
                _ => LibraryHealthTextKeys.EmptyQualitySuspect
            },
            ELibraryHealthSection.Covers => LibraryHealthTextKeys.EmptyCovers,
            ELibraryHealthSection.Tags => TagFilter switch
            {
                EIncompleteTagKind.MissingTrackNumber => LibraryHealthTextKeys.EmptyNumber,
                EIncompleteTagKind.MissingAlbumYear => LibraryHealthTextKeys.EmptyYear,
                _ => LibraryHealthTextKeys.EmptyGenre
            },
            ELibraryHealthSection.Consistency => ConsistencyFilter switch
            {
                EConsistencyFilter.Folders => LibraryHealthTextKeys.EmptyFolders,
                EConsistencyFilter.TrackCounts => LibraryHealthTextKeys.EmptyTrackCounts,
                EConsistencyFilter.Playlists => LibraryHealthTextKeys.EmptyPlaylists,
                _ => LibraryHealthTextKeys.EmptyMissingFiles
            },
            _ => ArtistFilter == EArtistFilter.Names ? LibraryHealthTextKeys.EmptyNames : LibraryHealthTextKeys.EmptyPhoto
        };
    }

    private string HelpOfVisibleList()
    {
        return SelectedSection switch
        {
            ELibraryHealthSection.Duplicates => _texts.Get(LibraryHealthTextKeys.HelpSameAlbum),
            ELibraryHealthSection.Quality => _texts.Get(QualityFilter switch
            {
                null => LibraryHealthTextKeys.HelpQualityAll,
                EQualityIssueKind.Low => LibraryHealthTextKeys.HelpQualityLow,
                EQualityIssueKind.Medium => LibraryHealthTextKeys.HelpQualityMedium,
                _ => LibraryHealthTextKeys.HelpQualitySuspect
            }),
            ELibraryHealthSection.Covers => _texts.Get(LibraryHealthTextKeys.HelpCovers),
            ELibraryHealthSection.Tags => TagFilter switch
            {
                EIncompleteTagKind.MissingTrackNumber => _texts.Format(LibraryHealthTextKeys.HelpNumber, LibraryHealthTexts.Number(CountTags(TagFilter))),
                EIncompleteTagKind.MissingAlbumYear => _texts.Format(LibraryHealthTextKeys.HelpYear, LibraryHealthTexts.Number(CountTags(TagFilter))),
                _ => _texts.Format(LibraryHealthTextKeys.HelpGenre, LibraryHealthTexts.Number(CountTags(TagFilter)))
            },
            ELibraryHealthSection.Consistency => _texts.Get(ConsistencyFilter switch
            {
                EConsistencyFilter.Folders => LibraryHealthTextKeys.HelpFolders,
                EConsistencyFilter.TrackCounts => LibraryHealthTextKeys.HelpTrackCounts,
                EConsistencyFilter.Playlists => LibraryHealthTextKeys.HelpPlaylists,
                _ => LibraryHealthTextKeys.HelpMissingFiles
            }),
            _ => _texts.Get(ArtistFilter == EArtistFilter.Names ? LibraryHealthTextKeys.HelpNames : LibraryHealthTextKeys.HelpPhoto)
        };
    }
}