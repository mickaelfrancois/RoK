using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.ViewModels.SmartPlaylistEditor.Services;

namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>
/// Draft of a smart playlist being created or edited. Nothing is written before <see cref="CreateCommand"/> or <see cref="SaveCommand"/>.
/// All database work goes through one gate: the application shares a single SQLite connection.
/// </summary>
public partial class SmartPlaylistEditorViewModel : ObservableObject
{
    private const int PreviewDisplayCount = 10;
    private const int DefaultTrackMaximum = 50;
    private const int MaxSuggestions = 8;

    private static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(300);

    private readonly SmartPlaylistEditorService _service;
    private readonly NavigationService _navigationService;
    private readonly IStringResourceProvider _resources;
    private readonly SmartPlaylistRuleCatalog _catalog;
    private readonly SmartPlaylistRuleMapper _mapper;
    private readonly SmartPlaylistTemplates _templates;
    private readonly IMessenger _messenger;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SmartPlaylistEditorViewModel> _logger;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<SmartPlaylistEntity, IReadOnlyList<string>> _nameCache = [];

    private CancellationTokenSource? _debounce;
    private Task _refreshTask = Task.CompletedTask;
    private List<TrackDto>? _previewTracks;
    private PlaylistHeaderDto? _persisted;

    private int _version;
    private int _previewVersion = -1;
    private bool _isLoading;
    private bool _isClosed;
    private bool _isPreviewRerolled;

    private string _snapshot = string.Empty;
    private string _generationSnapshot = string.Empty;

    private SmartPlaylistEditorStep _step = SmartPlaylistEditorStep.Template;
    private string _name = string.Empty;
    private int _trackMaximum = DefaultTrackMaximum;
    private bool _refreshOnPlay;
    private bool _isDirty;
    private bool _isBusy;
    private bool _isPreviewLoading;
    private int? _matchingCount;
    private int _retainedCount;
    private long _retainedDuration;

    public SmartPlaylistEditorViewModel(
        SmartPlaylistEditorService service,
        NavigationService navigationService,
        IStringResourceProvider resources,
        SmartPlaylistRuleCatalog catalog,
        SmartPlaylistRuleMapper mapper,
        SmartPlaylistTemplates templates,
        IMessenger messenger,
        TimeProvider timeProvider,
        ILogger<SmartPlaylistEditorViewModel> logger)
    {
        _messenger = Guard.NotNull(messenger);
        _service = Guard.NotNull(service);
        _navigationService = Guard.NotNull(navigationService);
        _resources = Guard.NotNull(resources);
        _catalog = Guard.NotNull(catalog);
        _mapper = Guard.NotNull(mapper);
        _templates = Guard.NotNull(templates);
        _timeProvider = Guard.NotNull(timeProvider);
        _logger = Guard.NotNull(logger);

        TemplateOptions =
        [
            .. templates.All.Select(template => new SmartPlaylistTemplateOption(
                template,
                resources.GetString(SmartPlaylistTextKeys.TemplateName(template.Id)),
                resources.GetString(SmartPlaylistTextKeys.TemplateRule(template.Id))))
        ];

        SortOptions =
        [
            .. Enum.GetValues<SmartPlaylistSelectBy>()
                .Select(sort => new SmartPlaylistSortOption(sort, resources.GetString(SmartPlaylistTextKeys.Sort(sort))))
        ];

        Texts = new SmartPlaylistEditorTexts(resources);

        Selections.CollectionChanged += (_, _) => OnSelectionsChanged();
    }

    public ObservableCollection<SmartPlaylistSelectionViewModel> Selections { get; } = [];

    /// <summary>First rows of the preview. The whole draw is kept for the creation.</summary>
    public ObservableCollection<SmartPlaylistPreviewRow> PreviewTracks { get; } = [];

    public IReadOnlyList<SmartPlaylistTemplateOption> TemplateOptions { get; }

    /// <summary>Sorts offered. One list for the page: replacing a list resets the selection of the control it feeds.</summary>
    public IReadOnlyList<SmartPlaylistSortOption> SortOptions { get; }

    /// <summary>Texts of the page that no item owns.</summary>
    public SmartPlaylistEditorTexts Texts { get; }

    /// <summary>The first selection, which the page edits in simple mode. Null before the rules step.</summary>
    public SmartPlaylistSelectionViewModel? PrimarySelection => Selections.FirstOrDefault();

    public bool IsMultiSelection => Selections.Count > 1;

    public SmartPlaylistEditorStep Step
    {
        get => _step;
        private set
        {
            if (!SetProperty(ref _step, value))
                return;

            OnPropertyChanged(nameof(IsTemplateStep));
            OnPropertyChanged(nameof(IsRulesStep));
            NotifyCommandStates();
        }
    }

    public bool IsTemplateStep => _step == SmartPlaylistEditorStep.Template;

    public bool IsRulesStep => _step == SmartPlaylistEditorStep.Rules;

    /// <summary>Id of the edited playlist, or null for a creation.</summary>
    public long? PlaylistId => _persisted?.Id;

    public bool IsNew => _persisted is null;

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
                OnDraftChanged(false);
        }
    }

    /// <summary>Total number of tracks kept.</summary>
    public int TrackMaximum
    {
        get => _trackMaximum;
        set
        {
            if (value < 1)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _trackMaximum, value))
                OnDraftChanged(true);
        }
    }

    public bool RefreshOnPlay
    {
        get => _refreshOnPlay;
        set
        {
            if (SetProperty(ref _refreshOnPlay, value))
                OnDraftChanged(false);
        }
    }

    /// <summary>True when the draft differs from what was loaded or started from.</summary>
    public bool IsDirty
    {
        get => _isDirty;
        private set => SetProperty(ref _isDirty, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
                NotifyCommandStates();
        }
    }

    public bool IsPreviewLoading
    {
        get => _isPreviewLoading;
        private set => SetProperty(ref _isPreviewLoading, value);
    }

    /// <summary>Tracks taken at each turn by all the selections together.</summary>
    public int TotalSelectionTracks => Selections.Sum(selection => selection.TrackCount);

    public string MixTotalText => string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.MixTotal), TotalSelectionTracks);

    public string MixSpreadText => string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.MixSpread), Selections.Count);

    public bool IsSingleSelection => Selections.Count == 1;

    /// <summary>True when a rule still lacks a value. Creation and saving are disabled then.</summary>
    public bool HasIncompleteRule => Selections.Any(selection => selection.HasIncompleteRule);

    /// <summary>Number of tracks matching the rules, without the limit. Null until the first count.</summary>
    public int? MatchingCount => _matchingCount;

    public int RetainedCount => _retainedCount;

    public string PreviewMatchingText => string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.PreviewMatching), _matchingCount ?? 0);

    public string PreviewRetainedText => string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.PreviewRetained), _retainedCount, FormatDuration(_retainedDuration));

    public string PreviewMoreText => _retainedCount > PreviewTracks.Count
        ? string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.PreviewMore), _retainedCount - PreviewTracks.Count)
        : string.Empty;

    /// <summary>Opens the editor on a stored playlist, or on the template step when there is none.</summary>
    /// <param name="args">Navigation parameter. A missing playlist id means a creation.</param>
    /// <returns>A task completing when the playlist is loaded.</returns>
    public async Task InitializeAsync(SmartPlaylistEditorOpenArgs? args)
    {
        if (args?.PlaylistId is not long playlistId)
        {
            Step = SmartPlaylistEditorStep.Template;
            return;
        }

        PlaylistHeaderDto? persisted = await LoadPersistedAsync(playlistId);

        if (persisted is null)
        {
            _navigationService.GoBack();
            return;
        }

        _persisted = persisted;
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(PlaylistId));

        IReadOnlyList<SmartPlaylistSelection> selections = persisted.Groups.Count > 0
            ? _mapper.FromGroups(persisted.Groups)
            : [_templates.Get(SmartPlaylistTemplateId.Blank).Selection with { TrackCount = persisted.TrackMaximum }];

        LoadDraft(persisted.Name, persisted.TrackMaximum, persisted.RefreshOnPlay, selections);
        Step = SmartPlaylistEditorStep.Rules;
        RequestPreviewRefresh(true);
    }

    /// <summary>Waits for the preview refresh in progress, including one scheduled while waiting.</summary>
    /// <returns>A task completing when the preview is up to date.</returns>
    public async Task WaitForPreviewAsync()
    {
        Task task;

        do
        {
            task = _refreshTask;
            await task;
        }
        while (!ReferenceEquals(task, _refreshTask));
    }

    /// <summary>Names of an entity that start with or contain the typed text, to suggest when entering a value.</summary>
    /// <param name="entity">Entity whose names are entered.</param>
    /// <param name="text">Text typed so far.</param>
    /// <returns>A few matching names, empty when the entity has no suggestions or the text is empty.</returns>
    public async Task<IReadOnlyList<string>> SuggestNamesAsync(SmartPlaylistEntity entity, string text)
    {
        string query = text.Trim();

        if (query.Length == 0 || _isClosed)
            return [];

        if (!_nameCache.TryGetValue(entity, out IReadOnlyList<string>? names))
        {
            await _gate.WaitAsync();

            try
            {
                names = await _service.GetNamesAsync(entity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load the {Entity} names to suggest", entity);

                return [];
            }
            finally
            {
                _gate.Release();
            }

            _nameCache[entity] = names;
        }

        return [.. names.Where(name => name.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(MaxSuggestions)];
    }

    /// <summary>Stops pending work. Call when the page is left.</summary>
    public void Close()
    {
        _isClosed = true;
        _debounce?.Cancel();
    }

    [RelayCommand]
    private void SelectTemplate(SmartPlaylistTemplateOption? option)
    {
        if (option is null)
            return;

        SmartPlaylistTemplate template = option.Template;
        string name = template.Id == SmartPlaylistTemplateId.Blank ? _resources.GetString("newPlaylist") : option.Name;

        LoadDraft(name, template.TrackMaximum, false, [template.Selection]);
        Step = SmartPlaylistEditorStep.Rules;
        RequestPreviewRefresh(true);
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        IsBusy = true;
        long? playlistId = null;

        await _gate.WaitAsync();

        try
        {
            IReadOnlyList<TrackDto> tracks = await GetTracksToStoreAsync() ?? [];

            playlistId = await _service.CreateAsync(BuildDraft(false), tracks);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create smart playlist '{Name}'", Name);
        }
        finally
        {
            _gate.Release();
            IsBusy = false;
        }

        if (playlistId is not long id)
        {
            NotifyError(SmartPlaylistTextKeys.CreateFailed);
            return;
        }

        Close();
        _navigationService.NavigateToSmartPlaylist(id);
        _navigationService.RemoveLastEntry();
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (_persisted is null)
            return;

        IsBusy = true;
        bool saved = false;

        await _gate.WaitAsync();

        try
        {
            bool replaceTracks = _isPreviewRerolled || CaptureGenerationState() != _generationSnapshot;
            IReadOnlyList<TrackDto>? tracks = replaceTracks ? await GetTracksToStoreAsync() : null;

            saved = await _service.SaveAsync(_persisted, BuildDraft(false), tracks);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save smart playlist {PlaylistId}", _persisted.Id);
        }
        finally
        {
            _gate.Release();
            IsBusy = false;
        }

        if (!saved)
        {
            NotifyError(SmartPlaylistTextKeys.SaveFailed);
            return;
        }

        _snapshot = CaptureState();
        _generationSnapshot = CaptureGenerationState();
        _isPreviewRerolled = false;
        IsDirty = false;

        Close();
        _navigationService.GoBack();
    }

    [RelayCommand]
    private void Cancel()
    {
        Close();
        _navigationService.GoBack();
    }

    [RelayCommand]
    private void Reroll()
    {
        if (_step != SmartPlaylistEditorStep.Rules || _isClosed)
            return;

        _refreshTask = RefreshPreviewAsync(_version, false, true);
    }

    private void NotifyError(string key)
    {
        _messenger.Send(new ShowNotificationMessage { Message = _resources.GetString(key), Type = NotificationType.Error });
    }

    [RelayCommand]
    private void AddSelection()
    {
        int position = Selections.Count == 0 ? 0 : Selections.Max(selection => selection.Position) + 1;
        SmartPlaylistSelection blank = _templates.Get(SmartPlaylistTemplateId.Blank).Selection with { Position = position, TrackCount = _trackMaximum };

        Selections.Add(CreateSelectionViewModel(blank));
        OnDraftChanged(true);
    }

    [RelayCommand]
    private void RemoveSelection(SmartPlaylistSelectionViewModel? selection)
    {
        if (selection is null || Selections.Count <= 1)
            return;

        if (Selections.Remove(selection))
            OnDraftChanged(true);
    }

    [RelayCommand]
    private void UseSingleSelection()
    {
        if (Selections.Count <= 1)
            return;

        while (Selections.Count > 1)
            Selections.RemoveAt(Selections.Count - 1);

        Selections[0].TrackCount = _trackMaximum;
        OnDraftChanged(true);
    }

    private bool CanCreate() => IsNew && CanSubmit();

    private bool CanSave() => !IsNew && CanSubmit();

    private bool CanSubmit() => !_isBusy && _step == SmartPlaylistEditorStep.Rules && !HasIncompleteRule && !string.IsNullOrWhiteSpace(_name);

    private async Task<PlaylistHeaderDto?> LoadPersistedAsync(long playlistId)
    {
        await _gate.WaitAsync();

        try
        {
            return await _service.LoadAsync(playlistId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load smart playlist {PlaylistId}", playlistId);
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void LoadDraft(string name, int trackMaximum, bool refreshOnPlay, IEnumerable<SmartPlaylistSelection> selections)
    {
        _isLoading = true;

        try
        {
            Name = name;
            TrackMaximum = trackMaximum;
            RefreshOnPlay = refreshOnPlay;
            Selections.Clear();

            foreach (SmartPlaylistSelection selection in selections)
                Selections.Add(CreateSelectionViewModel(selection));
        }
        finally
        {
            _isLoading = false;
        }

        _snapshot = CaptureState();
        _generationSnapshot = CaptureGenerationState();
        _isPreviewRerolled = false;
        _version++;
        IsDirty = false;
        NotifyCommandStates();
    }

    private SmartPlaylistSelectionViewModel CreateSelectionViewModel(SmartPlaylistSelection selection) =>
        new(selection, _catalog, _resources, OnDraftChanged, RemoveSelection);

    private void OnSelectionsChanged()
    {
        OnPropertyChanged(nameof(IsSingleSelection));
        OnPropertyChanged(nameof(IsMultiSelection));
        OnPropertyChanged(nameof(PrimarySelection));
        OnPropertyChanged(nameof(HasIncompleteRule));
        NotifyMixChanged();
        NotifyCommandStates();
    }

    private void NotifyMixChanged()
    {
        for (int index = 0; index < Selections.Count; index++)
            Selections[index].Index = index;

        OnPropertyChanged(nameof(TotalSelectionTracks));
        OnPropertyChanged(nameof(MixTotalText));
        OnPropertyChanged(nameof(MixSpreadText));
    }

    private void OnDraftChanged(bool affectsPreview)
    {
        if (_isLoading || _isClosed)
            return;

        IsDirty = CaptureState() != _snapshot;
        OnPropertyChanged(nameof(HasIncompleteRule));
        NotifyMixChanged();
        NotifyCommandStates();

        if (!affectsPreview)
            return;

        _version++;
        RequestPreviewRefresh(false);
    }

    private void RequestPreviewRefresh(bool immediate)
    {
        _debounce?.Cancel();
        _debounce?.Dispose();

        CancellationTokenSource cts = new();
        _debounce = cts;
        _refreshTask = RunRefreshAsync(_version, immediate, cts.Token);
    }

    private async Task RunRefreshAsync(int version, bool immediate, CancellationToken cancellationToken)
    {
        try
        {
            if (!immediate)
                await Task.Delay(DebounceDelay, _timeProvider, cancellationToken);

            await RefreshPreviewAsync(version, true);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RefreshPreviewAsync(int version, bool recount, bool isReroll = false)
    {
        await _gate.WaitAsync();

        try
        {
            if (_isClosed || version != _version)
                return;

            PlaylistHeaderDto draft = BuildDraft(true);
            int? count = null;

            IsPreviewLoading = true;

            if (recount)
            {
                count = await _service.CountAsync(draft.Groups);

                if (version != _version)
                    return;
            }

            List<TrackDto> tracks = await _service.GeneratePreviewAsync(draft);

            if (version != _version)
                return;

            ApplyPreview(count, tracks, version);

            if (isReroll)
                _isPreviewRerolled = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh the smart playlist preview");
        }
        finally
        {
            if (version == _version)
                IsPreviewLoading = false;

            _gate.Release();
        }
    }

    private void ApplyPreview(int? count, List<TrackDto> tracks, int version)
    {
        if (count is not null)
            _matchingCount = count;

        _previewTracks = tracks;
        _previewVersion = version;
        _retainedCount = tracks.Count;
        _retainedDuration = tracks.Sum(track => track.Duration);

        PreviewTracks.Clear();

        foreach ((TrackDto track, int index) in tracks.Take(PreviewDisplayCount).Select((track, index) => (track, index)))
            PreviewTracks.Add(new SmartPlaylistPreviewRow(index + 1, track.Title, track.ArtistName, SmartPlaylistPreviewRow.FormatTrackDuration(track.Duration)));

        OnPropertyChanged(nameof(MatchingCount));
        OnPropertyChanged(nameof(RetainedCount));
        OnPropertyChanged(nameof(PreviewMatchingText));
        OnPropertyChanged(nameof(PreviewRetainedText));
        OnPropertyChanged(nameof(PreviewMoreText));
    }

    private async Task<IReadOnlyList<TrackDto>?> GetTracksToStoreAsync()
    {
        if (_previewTracks is not null && _previewVersion == _version)
            return _previewTracks;

        try
        {
            return await _service.GeneratePreviewAsync(BuildDraft(true));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate the tracks of the smart playlist, the stored tracks are kept");

            return null;
        }
    }

    private List<SmartPlaylistSelection> CaptureSelections(bool completeOnly)
    {
        List<SmartPlaylistSelection> selections = [.. Selections.Select(selection => selection.ToSelection(completeOnly))];

        if (selections.Count == 1 && selections[0].TrackCount < 1)
            selections[0] = selections[0] with { TrackCount = _trackMaximum };

        return selections;
    }

    private PlaylistHeaderDto BuildDraft(bool completeOnly) => new()
    {
        Id = _persisted?.Id ?? 0,
        Name = _name.Trim(),
        Type = (int)PlaylistType.Smart,
        TrackMaximum = _trackMaximum,
        RefreshOnPlay = _refreshOnPlay,
        Groups = _mapper.ToGroups(CaptureSelections(completeOnly))
    };

    private string CaptureState() => JsonSerializer.Serialize(new DraftState(_name, _trackMaximum, _refreshOnPlay, _mapper.ToGroups(CaptureSelections(false))));

    private string CaptureGenerationState()
    {
        List<PlaylistGroupDto> groups = _mapper.ToGroups(CaptureSelections(false));

        foreach (PlaylistGroupDto group in groups)
        {
            group.Name = string.Empty;
            group.Position = 0;
        }

        return JsonSerializer.Serialize(new DraftState(string.Empty, _trackMaximum, false, groups));
    }

    private void NotifyCommandStates()
    {
        CreateCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    private string FormatDuration(long seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(seconds);

        if (time.TotalHours < 1)
            return string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.DurationMinutes), (int)time.TotalMinutes);

        return string.Format(CultureInfo.CurrentCulture, _resources.GetString(SmartPlaylistTextKeys.DurationHours), (int)time.TotalHours, time.Minutes);
    }

    private sealed record DraftState(string Name, int TrackMaximum, bool RefreshOnPlay, List<PlaylistGroupDto> Groups);
}