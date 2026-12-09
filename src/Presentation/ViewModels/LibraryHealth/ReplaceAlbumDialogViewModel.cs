using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Services;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>What the replacement does to a row of the album.</summary>
public enum ERowState
{
    Replaced,
    Added,
    Unchanged,
    Removed,
    ToReview
}

/// <summary>A ripped file the user can pair with a track, or the choice to keep the current track.</summary>
/// <param name="Path">Path of the ripped file; <see langword="null"/> keeps the current track.</param>
/// <param name="Label">The text of the choice.</param>
public sealed record ReplaceChoice(string? Path, string Label);

/// <summary>One radio button of a row to check: a ripped file, or keeping the current track.</summary>
/// <param name="row">The row the choice belongs to.</param>
/// <param name="choice">The choice.</param>
public sealed class ReplaceChoiceOption(AfterTrackRow row, ReplaceChoice choice) : ObservableObject
{
    /// <summary>Gets the choice.</summary>
    public ReplaceChoice Choice => choice;

    /// <summary>Gets the text of the radio button.</summary>
    public string Label => choice.Label;

    /// <summary>Gets the group shared by the radio buttons of the row.</summary>
    public string GroupName => row.GroupName;

    /// <summary>Gets or sets whether the choice is in force. Checking it picks the choice; unchecking it does nothing, since another one gets checked.</summary>
    public bool IsSelected
    {
        get => row.SelectedChoice == choice;
        set
        {
            if (value)
                row.SelectedChoice = choice;
        }
    }

    /// <summary>Tells the view that the choice in force changed.</summary>
    internal void Refresh() => OnPropertyChanged(nameof(IsSelected));
}

/// <summary>One check of the summary above the tracks: a green mark when it is fine, a warning otherwise.</summary>
/// <param name="IsOk">Whether nothing needs the user's attention.</param>
/// <param name="Text">What was checked and its outcome.</param>
public sealed record ReplaceCheck(bool IsOk, string Text)
{
    /// <summary>Gets whether the warning mark is shown.</summary>
    public bool IsWarning => !IsOk;
}

/// <summary>A track as the library holds it now.</summary>
/// <param name="Number">The track number, or a dash.</param>
/// <param name="Title">The title.</param>
/// <param name="Quality">The bitrate and the duration.</param>
public sealed record CurrentTrackRow(string Number, string Title, string Quality);

/// <summary>One line of the comparison: the track as the library holds it now, and what the album holds after.</summary>
/// <param name="Current">The track now; <see langword="null"/> for a ripped file that is added.</param>
/// <param name="After">The row after the replacement.</param>
public sealed record ReplaceRowPair(CurrentTrackRow? Current, AfterTrackRow After)
{
    /// <summary>Gets the track number now, or a dash.</summary>
    public string CurrentNumber => Current?.Number ?? LibraryHealthTexts.Dash;

    /// <summary>Gets the title now, or a dash for an addition.</summary>
    public string CurrentTitle => Current?.Title ?? LibraryHealthTexts.Dash;

    /// <summary>Gets the bitrate and the duration now, empty for an addition.</summary>
    public string CurrentQuality => Current?.Quality ?? string.Empty;
}

/// <summary>A track as the album holds it after the replacement.</summary>
public sealed class AfterTrackRow : ObservableObject
{
    private readonly Action<AfterTrackRow, ReplaceChoice>? _onChoice;
    private ReplaceChoice? _selectedChoice;
    private List<ReplaceChoiceOption>? _options;

    /// <summary>Creates the row.</summary>
    /// <param name="onChoice">Runs when the user picks another choice; <see langword="null"/> for a row without choices.</param>
    public AfterTrackRow(Action<AfterTrackRow, ReplaceChoice>? onChoice = null)
    {
        _onChoice = onChoice;
    }

    /// <summary>Gets the id of the library track the row is about; <see langword="null"/> for an added file.</summary>
    public long? TrackId { get; init; }

    public string Number { get; init; } = string.Empty;

    /// <summary>Gets the title the track gets: the cleaned title of the ripped file when it is replaced.</summary>
    public string Title { get; init; } = string.Empty;

    public string FileName { get; init; } = string.Empty;

    /// <summary>Gets the bitrate and the duration.</summary>
    public string Quality { get; init; } = string.Empty;

    public ERowState State { get; init; }

    public string StateText { get; init; } = string.Empty;

    /// <summary>Gets why the row is to check; empty for the other states.</summary>
    public string Reason { get; init; } = string.Empty;

    public bool HasReason => Reason.Length > 0;

    /// <summary>Gets the choices of a row to check: the candidate files, then "keep the current track".</summary>
    public IReadOnlyList<ReplaceChoice> Choices { get; init; } = [];

    public bool HasChoices => Choices.Count > 0;

    /// <summary>Gets the radio buttons of a row to check, one per choice.</summary>
    public IReadOnlyList<ReplaceChoiceOption> Options => _options ??= [.. Choices.Select(choice => new ReplaceChoiceOption(this, choice))];

    /// <summary>Gets the group of the radio buttons of the row, unique in the dialog.</summary>
    public string GroupName => string.Create(CultureInfo.InvariantCulture, $"ReplaceTrack{TrackId}");

    /// <summary>Gets the accessible name of the list of choices, which names the track; empty for a row without choices.</summary>
    public string ChoiceLabel { get; init; } = string.Empty;

    /// <summary>Gets whether the ripped file carries another title than the track, beyond letter case and ripper markers.</summary>
    public bool TitleDiffers { get; init; }

    /// <summary>Gets the tooltip of the warning mark of a row whose title changes; empty otherwise.</summary>
    public string TitleDiffersText { get; init; } = string.Empty;

    /// <summary>Gets whether the green mark is shown: the track is replaced by a file with the same title.</summary>
    public bool IsOk => State == ERowState.Replaced && !TitleDiffers;

    /// <summary>Gets whether the warning mark is shown: the row is to check, or its title changes.</summary>
    public bool IsWarning => State == ERowState.ToReview || TitleDiffers;

    /// <summary>Gets or sets the choice in force. A change by the user asks the view model to preview again.</summary>
    public ReplaceChoice? SelectedChoice
    {
        get => _selectedChoice;
        set
        {
            if (value is null || value == _selectedChoice)
                return;

            if (!SetProperty(ref _selectedChoice, value))
                return;

            RefreshOptions();
            _onChoice?.Invoke(this, value);
        }
    }

    /// <summary>Sets the choice in force without asking for a new preview.</summary>
    /// <param name="choice">The choice.</param>
    public void SetSelection(ReplaceChoice? choice)
    {
        if (SetProperty(ref _selectedChoice, choice, nameof(SelectedChoice)))
            RefreshOptions();
    }

    private void RefreshOptions()
    {
        foreach (var option in _options ?? [])
            option.Refresh();
    }
}

/// <summary>
/// Drives the dialog that replaces an album by a rip: what the library holds now, what it holds after, the rows the user must check,
/// the reasons that block the replacement. It holds no UI type.
/// </summary>
public sealed partial class ReplaceAlbumDialogViewModel : ObservableObject
{
    private readonly ILibraryHealthActions _actions;
    private readonly ReplaceAlbumTexts _texts;
    private readonly Dictionary<long, string?> _forced = [];
    private readonly Dictionary<long, (EReviewReason Reason, IReadOnlyList<RipFile> Candidates)> _reviews = [];
    private long _albumId;
    private string _ripFolder = string.Empty;
    private RipFolderContent? _rips;
    private AlbumReplacementPreview? _preview;
    private IReadOnlyList<ReplaceBlocker> _planBlockers = [];
    private bool _coverShown;
    private bool _modeSetByCode;

    /// <summary>Creates the view model.</summary>
    /// <param name="actions">The actions that preview and apply the replacement.</param>
    /// <param name="texts">Builds the texts.</param>
    public ReplaceAlbumDialogViewModel(ILibraryHealthActions actions, ReplaceAlbumTexts texts)
    {
        _actions = actions;
        _texts = texts;
    }

    /// <summary>Gets the title of the dialog.</summary>
    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    /// <summary>Gets the name the album has now.</summary>
    [ObservableProperty]
    public partial string CurrentName { get; set; } = string.Empty;

    /// <summary>Gets the album name the rip carries; the album takes it unless <see cref="KeepCurrentName"/> is set.</summary>
    [ObservableProperty]
    public partial string RipName { get; set; } = string.Empty;

    /// <summary>Gets whether the rip names the album differently, so the user can choose the name.</summary>
    [ObservableProperty]
    public partial bool HasNameChoice { get; set; }

    /// <summary>Gets or sets whether the album keeps its current name.</summary>
    [ObservableProperty]
    public partial bool KeepCurrentName { get; set; }

    /// <summary>Gets or sets whether the album takes the name of the rip: the opposite of <see cref="KeepCurrentName"/>.</summary>
    public bool UseRipName
    {
        get => !KeepCurrentName;
        set => KeepCurrentName = !value;
    }

    /// <summary>Gets whether the rip folder has a cover, so the user can choose to copy it.</summary>
    [ObservableProperty]
    public partial bool HasCoverChoice { get; set; }

    /// <summary>Gets or sets whether the rip cover replaces the album cover; checked at first.</summary>
    [ObservableProperty]
    public partial bool CopyCover { get; set; }

    /// <summary>Gets the sizes of the rip cover and of the current cover.</summary>
    [ObservableProperty]
    public partial string CoverText { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets whether the rip is taken as it is: every ripped file goes in and the tracks without a ripped file are removed.
    /// Checked at first when the rip differs a lot from the album; a change by the user previews again.
    /// </summary>
    [ObservableProperty]
    public partial bool ReplaceWholeAlbum { get; set; }

    /// <summary>Gets the artist line: the artist does not change.</summary>
    [ObservableProperty]
    public partial string ArtistText { get; set; } = string.Empty;

    /// <summary>Gets the genre line: the genre does not change.</summary>
    [ObservableProperty]
    public partial string GenreText { get; set; } = string.Empty;

    /// <summary>Gets the quality line: the bitrates before and after.</summary>
    [ObservableProperty]
    public partial string QualityText { get; set; } = string.Empty;

    /// <summary>Gets the lines of the comparison, one per track: now on the left, after on the right.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ReplaceRowPair> Rows { get; set; } = [];

    /// <summary>Gets the checks shown above the tracks: same number of tracks, same titles, rows to check, tracks without file.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ReplaceCheck> Checks { get; set; } = [];

    /// <summary>Gets the reasons that block the replacement, as sentences.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBlockers))]
    [NotifyPropertyChangedFor(nameof(CanImport))]
    public partial IReadOnlyList<string> Blockers { get; set; } = [];

    /// <summary>Gets the banner: files sent to the Recycle Bin, files copied, playback stopped.</summary>
    [ObservableProperty]
    public partial string NoticeText { get; set; } = string.Empty;

    /// <summary>Gets whether a preview or the replacement is running.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanImport))]
    [NotifyPropertyChangedFor(nameof(CanChangeMode))]
    public partial bool IsBusy { get; set; }

    /// <summary>Gets the message of the last refusal, empty when there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string ErrorText { get; set; } = string.Empty;

    /// <summary>Gets the message of the refusal that stopped the first preview, empty when the dialog loaded.</summary>
    public string LoadError { get; private set; } = string.Empty;

    /// <summary>Gets what the replacement did; <see langword="null"/> until it ran.</summary>
    public AlbumReplacementOutcome? Outcome { get; private set; }

    /// <summary>Gets the folder of the rip.</summary>
    public string RipFolder => _ripFolder;

    /// <summary>Gets the library folder of the album, empty when the album has no single folder.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAlbumFolder))]
    public partial string AlbumFolder { get; set; } = string.Empty;

    /// <summary>Gets whether the album has a single library folder to show.</summary>
    public bool HasAlbumFolder => AlbumFolder.Length > 0;

    /// <summary>Opens the folder of the rip in the file explorer.</summary>
    [RelayCommand]
    private Task OpenRipFolderAsync() => _actions.OpenAlbumFolderAsync(_ripFolder);

    /// <summary>Opens the library folder of the album in the file explorer.</summary>
    [RelayCommand]
    private Task OpenAlbumFolderAsync() => HasAlbumFolder ? _actions.OpenAlbumFolderAsync(AlbumFolder) : Task.CompletedTask;

    public bool HasBlockers => Blockers.Count > 0;

    public bool HasError => ErrorText.Length > 0;

    /// <summary>Gets whether the "Import" button is available: a preview is shown, nothing blocks it and nothing is running.</summary>
    public bool CanImport => _preview is not null && Blockers.Count == 0 && !IsBusy;

    /// <summary>Gets whether the user can switch <see cref="ReplaceWholeAlbum"/>: a preview is shown and nothing is running.</summary>
    public bool CanChangeMode => _preview is not null && !IsBusy;

    public string ImportText => _texts.Get(ReplaceAlbumTextKeys.Import);

    public string WholeAlbumText => _texts.Get(ReplaceAlbumTextKeys.WholeAlbum);

    public string RipFolderLabel => _texts.Get(ReplaceAlbumTextKeys.RipFolderLabel);

    public string AlbumFolderLabel => _texts.Get(ReplaceAlbumTextKeys.AlbumFolderLabel);

    public string OpenFolderText => _texts.Get(LibraryHealthTextKeys.OpenFolderTip);

    public string CancelText => _texts.Get(ReplaceAlbumTextKeys.Cancel);

    public string BusyText => _texts.Get(ReplaceAlbumTextKeys.Busy);

    public string CoverReplaceText => _texts.Get(ReplaceAlbumTextKeys.CoverReplace);

    public string CurrentNameText => _texts.Format(ReplaceAlbumTextKeys.NameCurrent, CurrentName);

    public string RipNameText => _texts.Format(ReplaceAlbumTextKeys.NameRip, RipName);

    public string CurrentSectionText => _texts.Get(ReplaceAlbumTextKeys.CurrentSection);

    public string AfterSectionText => _texts.Get(ReplaceAlbumTextKeys.AfterSection);

    public string NumberHeader => _texts.Get(ReplaceAlbumTextKeys.ColNumber);

    public string TitleHeader => _texts.Get(ReplaceAlbumTextKeys.ColTitle);

    public string QualityHeader => _texts.Get(ReplaceAlbumTextKeys.ColQuality);

    public string StateHeader => _texts.Get(ReplaceAlbumTextKeys.ColState);

    /// <summary>Reads the rip folder and shows what the replacement would do.</summary>
    /// <param name="albumId">The library album.</param>
    /// <param name="ripFolder">The folder of the rip.</param>
    /// <returns><see langword="true"/> when the preview is shown; otherwise <see cref="LoadError"/> tells why.</returns>
    public async Task<bool> LoadAsync(long albumId, string ripFolder)
    {
        _albumId = albumId;
        _ripFolder = ripFolder;
        IsBusy = true;

        try
        {
            var result = await _actions.PreviewReplacementAsync(albumId, ripFolder, new Dictionary<long, string?>(_forced), null, ReplaceWholeAlbum);

            if (result.Preview is not { } preview)
            {
                LoadError = _texts.Error(result.ErrorCode, result.ErrorMessage);

                return false;
            }

            _rips = preview.Rips;

            if (preview.WholeReplacementSuggested)
                preview = await WholeAlbumPreviewAsync(preview);

            Show(await WithRipChosenAsync(preview));

            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Applies the choice the user made on a row to check, then previews again from the files already read.</summary>
    /// <param name="row">The row.</param>
    /// <param name="choice">The choice.</param>
    /// <returns>A task that ends once the new preview is shown.</returns>
    public async Task SelectChoiceAsync(AfterTrackRow row, ReplaceChoice choice)
    {
        if (row.TrackId is not { } trackId || _preview is null || IsBusy)
            return;

        var before = new Dictionary<long, string?>(_forced);

        _forced[trackId] = choice.Path;
        row.SetSelection(choice);
        ErrorText = string.Empty;
        IsBusy = true;

        try
        {
            var result = await _actions.PreviewReplacementAsync(_albumId, _ripFolder, new Dictionary<long, string?>(_forced), _rips, ReplaceWholeAlbum);

            if (result.Preview is not { } preview)
            {
                _forced.Clear();

                foreach (var pair in before)
                    _forced[pair.Key] = pair.Value;

                ErrorText = _texts.Error(result.ErrorCode, result.ErrorMessage);
                Show(_preview);

                return;
            }

            Show(preview);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Replaces the album with the plan the user confirmed.</summary>
    /// <returns><see langword="true"/> when the album was replaced; otherwise <see cref="ErrorText"/> tells why.</returns>
    public async Task<bool> ImportAsync()
    {
        if (_preview is not { } preview || !CanImport)
            return false;

        IsBusy = true;
        ErrorText = string.Empty;

        try
        {
            var name = KeepCurrentName && HasNameChoice ? CurrentName : null;
            var result = await _actions.ReplaceAlbumAsync(_albumId, _ripFolder, new Dictionary<long, string?>(_forced), name, CopyCover && HasCoverChoice, preview.PlanKey, ReplaceWholeAlbum);

            if (result.Outcome is not { } outcome)
            {
                ErrorText = _texts.Error(result.ErrorCode, result.ErrorMessage);

                return false;
            }

            Outcome = outcome;

            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Show(AlbumReplacementPreview preview)
    {
        _preview = preview;

        var plan = preview.Plan;

        RememberReviews(plan);

        if (plan.Album is { } album)
        {
            Title = _texts.Format(ReplaceAlbumTextKeys.Title, album.Name);
            CurrentName = album.Name;
            ArtistText = _texts.Format(ReplaceAlbumTextKeys.Artist, album.ArtistName);
            GenreText = _texts.Format(ReplaceAlbumTextKeys.Genre, string.IsNullOrWhiteSpace(album.GenreName) ? LibraryHealthTexts.Dash : album.GenreName);
            BuildRows(plan, album);
            Checks = BuildChecks(album.Tracks.Count, preview.Rips.Rips.Count);
        }

        AlbumFolder = plan.TargetFolder;
        RipName = plan.RipAlbumName;
        HasNameChoice = plan.AlbumNameDiffers;
        ShowCover(preview.Cover);
        QualityText = _texts.Format(ReplaceAlbumTextKeys.Quality, _texts.Bitrate(preview.Before), _texts.Bitrate(preview.After));
        NoticeText = _texts.Format(
            ReplaceAlbumTextKeys.Notice,
            LibraryHealthTexts.Number(plan.Replacements.Count + plan.RemovedTracks.Count),
            LibraryHealthTexts.Number(plan.Replacements.Count + plan.Additions.Count))
            + " " + _texts.Get(ReplaceAlbumTextKeys.UnchangedBody);
        _planBlockers = plan.Blockers;
        RefreshBlockers();
        OnPropertyChanged(nameof(CanImport));
        OnPropertyChanged(nameof(CanChangeMode));
        OnPropertyChanged(nameof(CurrentNameText));
        OnPropertyChanged(nameof(RipNameText));
    }

    partial void OnReplaceWholeAlbumChanged(bool value)
    {
        if (!_modeSetByCode)
            _ = ChangeModeAsync(value);
    }

    /// <summary>
    /// Previews again in the other mode. The pairings the user forced are dropped: "keep the track" in one mode is "remove it" in the other.
    /// Falls back to the previous mode when the new preview is refused.
    /// </summary>
    private async Task ChangeModeAsync(bool whole)
    {
        if (_preview is not { } previous || IsBusy)
        {
            SetModeByCode(!whole);

            return;
        }

        var forced = new Dictionary<long, string?>(_forced);
        var reviews = new Dictionary<long, (EReviewReason Reason, IReadOnlyList<RipFile> Candidates)>(_reviews);

        _forced.Clear();
        _reviews.Clear();
        ErrorText = string.Empty;
        IsBusy = true;

        try
        {
            var result = await _actions.PreviewReplacementAsync(_albumId, _ripFolder, new Dictionary<long, string?>(), _rips, whole);

            if (result.Preview is not { } preview)
            {
                Restore(_texts.Error(result.ErrorCode, result.ErrorMessage));

                return;
            }

            Show(await WithRipChosenAsync(preview));
        }
        catch (Exception ex)
        {
            Restore(_texts.Error(null, ex.Message));
        }
        finally
        {
            IsBusy = false;
        }

        void Restore(string error)
        {
            _forced.Clear();
            _reviews.Clear();

            foreach (var pair in forced)
                _forced[pair.Key] = pair.Value;

            foreach (var pair in reviews)
                _reviews[pair.Key] = pair.Value;

            SetModeByCode(!whole);
            ErrorText = error;
            Show(previous);
        }
    }

    /// <summary>Previews with the rip taken as it is and checks the box; keeps <paramref name="preview"/> when that preview is refused.</summary>
    private async Task<AlbumReplacementPreview> WholeAlbumPreviewAsync(AlbumReplacementPreview preview)
    {
        var result = await _actions.PreviewReplacementAsync(_albumId, _ripFolder, new Dictionary<long, string?>(_forced), _rips, true);

        if (result.Preview is not { } whole)
            return preview;

        SetModeByCode(true);

        return whole;
    }

    private void SetModeByCode(bool whole)
    {
        _modeSetByCode = true;

        try
        {
            ReplaceWholeAlbum = whole;
        }
        finally
        {
            _modeSetByCode = false;
        }
    }

    partial void OnKeepCurrentNameChanged(bool value)
    {
        OnPropertyChanged(nameof(UseRipName));
        RefreshBlockers();
    }

    private void RefreshBlockers()
    {
        var keepName = KeepCurrentName && HasNameChoice;

        Blockers = [.. _planBlockers.Where(blocker => !(keepName && blocker.Kind == EReplaceBlocker.AlbumNameTaken)).Select(_texts.Blocker)];
    }

    private void ShowCover(CoverChoice? cover)
    {
        HasCoverChoice = cover is not null;

        if (cover is null)
            return;

        var current = cover.Current is { } now ? Size(now) : _texts.Get(ReplaceAlbumTextKeys.CoverNone);
        CoverText = _texts.Format(ReplaceAlbumTextKeys.CoverSizes, Size(cover.Rip), current);

        if (!_coverShown)
            CopyCover = true;

        _coverShown = true;
    }

    private string Size(AlbumCover cover) => string.Create(CultureInfo.InvariantCulture, $"{cover.Width}×{cover.Height}, ") + _texts.Size(cover.Bytes);

    private List<ReplaceCheck> BuildChecks(int trackCount, int ripCount)
    {
        var number = LibraryHealthTexts.Number;
        var titlesDiffer = Rows.Count(pair => pair.After.TitleDiffers);
        var toReview = Rows.Count(pair => pair.After.State == ERowState.ToReview);
        var withoutFile = Rows.Count(pair => pair.After.State == ERowState.Unchanged);
        var removed = Rows.Count(pair => pair.After.State == ERowState.Removed);

        List<ReplaceCheck> checks =
        [
            trackCount == ripCount
                ? new ReplaceCheck(true, _texts.Format(ReplaceAlbumTextKeys.CheckCountSame, number(trackCount)))
                : new ReplaceCheck(false, _texts.Format(ReplaceAlbumTextKeys.CheckCountDiffers, number(trackCount), number(ripCount))),
            titlesDiffer == 0
                ? new ReplaceCheck(true, _texts.Get(ReplaceAlbumTextKeys.CheckTitlesSame))
                : new ReplaceCheck(false, _texts.Format(ReplaceAlbumTextKeys.CheckTitlesDiffer, number(titlesDiffer)))
        ];

        if (toReview > 0)
            checks.Add(new ReplaceCheck(false, _texts.Format(ReplaceAlbumTextKeys.CheckToReview, number(toReview))));

        if (withoutFile > 0)
            checks.Add(new ReplaceCheck(false, _texts.Format(ReplaceAlbumTextKeys.CheckWithoutFile, number(withoutFile))));

        if (removed > 0)
            checks.Add(new ReplaceCheck(false, _texts.Format(ReplaceAlbumTextKeys.CheckRemoved, number(removed))));

        return checks;
    }

    private void BuildRows(ReplaceAlbumPlan plan, LibraryAlbum album)
    {
        var replacements = plan.Replacements.ToDictionary(replacement => replacement.Track.Id);
        var reviewed = plan.Reviews.Select(review => review.Track.Id).ToHashSet();
        var removed = plan.RemovedTracks.Select(track => track.Id).ToHashSet();
        var after = new List<(int Order, CurrentTrackRow? Current, AfterTrackRow Row)>();

        foreach (var track in album.Tracks.OrderBy(OrderOf).ThenBy(track => track.Title, StringComparer.OrdinalIgnoreCase))
        {
            var currentRow = new CurrentTrackRow(ReplaceAlbumTexts.TrackNumber(track.TrackNumber), track.Title, _texts.Quality(track.Bitrate, track.DurationSeconds));
            replacements.TryGetValue(track.Id, out var replacement);

            var row = reviewed.Contains(track.Id) || _forced.ContainsKey(track.Id)
                ? ReviewRow(track, replacement, removed.Contains(track.Id), plan.ReplacesWholeAlbum)
                : replacement is null ? UnpairedRow(track, removed.Contains(track.Id)) : ReplacedRow(replacement, ERowState.Replaced);

            after.Add((OrderOf(row, track), currentRow, row));
        }

        foreach (var addition in plan.Additions)
        {
            var rip = addition.Rip;

            after.Add((rip.TrackNumber is > 0 ? rip.TrackNumber.Value : int.MaxValue, null, new AfterTrackRow
            {
                Number = ReplaceAlbumTexts.TrackNumber(rip.TrackNumber),
                Title = TitleMatcher.CleanTitle(rip.Title),
                FileName = Path.GetFileName(addition.Destination),
                Quality = _texts.Quality(rip.Bitrate, rip.DurationSeconds),
                State = ERowState.Added,
                StateText = _texts.State(ERowState.Added)
            }));
        }

        Rows = [.. after.OrderBy(item => item.Order).ThenBy(item => item.Row.Title, StringComparer.OrdinalIgnoreCase).Select(item => new ReplaceRowPair(item.Current, item.Row))];
    }

    private AfterTrackRow ReviewRow(LibraryTrack track, TrackReplacement? replacement, bool isRemoved, bool replacesWholeAlbum)
    {
        var known = _reviews.TryGetValue(track.Id, out var review);
        IReadOnlyList<RipFile> candidates = known ? review.Candidates : replacement is null ? [] : [replacement.Rip];
        var choices = candidates
            .Select(rip => new ReplaceChoice(rip.Path, $"{RipTitle(rip)} · {_texts.Quality(rip.Bitrate, rip.DurationSeconds)}"))
            .Append(new ReplaceChoice(null, _texts.Get(replacesWholeAlbum ? ReplaceAlbumTextKeys.ChoiceRemove : ReplaceAlbumTextKeys.ChoiceKeep)))
            .ToList();

        var selected = replacement is null
            ? choices[^1]
            : choices.FirstOrDefault(choice => string.Equals(choice.Path, replacement.Rip.Path, StringComparison.OrdinalIgnoreCase)) ?? choices[^1];

        var gap = replacement is null ? 0 : Math.Abs((int)(replacement.Rip.DurationSeconds - track.DurationSeconds));
        var shown = replacement is null ? UnpairedRow(track, isRemoved) : ReplacedRow(replacement, ERowState.ToReview);
        var row = new AfterTrackRow(OnChoice)
        {
            TrackId = track.Id,
            Number = shown.Number,
            Title = shown.Title,
            TitleDiffers = shown.TitleDiffers,
            TitleDiffersText = shown.TitleDiffersText,
            FileName = shown.FileName,
            Quality = shown.Quality,
            State = ERowState.ToReview,
            StateText = _texts.State(ERowState.ToReview),
            Reason = _texts.Reason(known ? review.Reason : EReviewReason.Ambiguous, gap),
            Choices = choices,
            ChoiceLabel = _texts.Format(ReplaceAlbumTextKeys.ChoiceLabel, track.Title)
        };

        row.SetSelection(selected);

        return row;
    }

    private AfterTrackRow ReplacedRow(TrackReplacement replacement, ERowState state)
    {
        var rip = replacement.Rip;
        var title = TitleMatcher.CleanTitle(rip.Title);
        var titleDiffers = TitleMatcher.NormalizeTitle(rip.Title) != TitleMatcher.NormalizeTitle(replacement.Track.Title);

        return new AfterTrackRow
        {
            TrackId = replacement.Track.Id,
            TitleDiffers = titleDiffers,
            TitleDiffersText = titleDiffers ? _texts.Format(ReplaceAlbumTextKeys.TitleChanged, replacement.Track.Title) : string.Empty,
            Number = ReplaceAlbumTexts.TrackNumber(rip.TrackNumber ?? replacement.Track.TrackNumber),
            Title = title.Length > 0 ? title : replacement.Track.Title,
            FileName = Path.GetFileName(replacement.Destination),
            Quality = _texts.Quality(rip.Bitrate, rip.DurationSeconds),
            State = state,
            StateText = _texts.State(state)
        };
    }

    /// <summary>A track without a ripped file: kept as it is, or removed when the rip is taken as it is.</summary>
    private AfterTrackRow UnpairedRow(LibraryTrack track, bool isRemoved)
    {
        if (isRemoved)
        {
            return new AfterTrackRow
            {
                TrackId = track.Id,
                Number = LibraryHealthTexts.Dash,
                Title = LibraryHealthTexts.Dash,
                FileName = string.Empty,
                Quality = string.Empty,
                State = ERowState.Removed,
                StateText = _texts.State(ERowState.Removed)
            };
        }

        var state = ERowState.Unchanged;

        return new AfterTrackRow
        {
            TrackId = track.Id,
            Number = ReplaceAlbumTexts.TrackNumber(track.TrackNumber),
            Title = track.Title,
            FileName = Path.GetFileName(track.MusicFile),
            Quality = _texts.Quality(track.Bitrate, track.DurationSeconds),
            State = state,
            StateText = _texts.State(state)
        };
    }

    private void OnChoice(AfterTrackRow row, ReplaceChoice choice) => _ = SelectChoiceAsync(row, choice);

    private static string RipTitle(RipFile rip)
    {
        var title = TitleMatcher.CleanTitle(rip.Title);

        return title.Length > 0 ? title : Path.GetFileName(rip.Path);
    }

    /// <summary>
    /// Picks a ripped file for every row to check that would keep its current track, so the rip is the choice checked at first;
    /// the user can still keep the current track. Falls back to the first preview when the new one is refused.
    /// </summary>
    private async Task<AlbumReplacementPreview> WithRipChosenAsync(AlbumReplacementPreview preview)
    {
        var plan = preview.Plan;
        var used = plan.Replacements.Select(replacement => replacement.Rip.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var chosen = new Dictionary<long, string?>();

        foreach (var review in plan.Reviews)
        {
            if (review.Current is { } current && plan.Replacements.Contains(current))
                continue;

            var rip = review.Candidates.FirstOrDefault(candidate => !used.Contains(candidate.Path));

            if (rip is null)
                continue;

            used.Add(rip.Path);
            chosen[review.Track.Id] = rip.Path;
        }

        if (chosen.Count == 0)
            return preview;

        RememberReviews(plan);

        var forced = new Dictionary<long, string?>(_forced);

        foreach (var pair in chosen)
            forced[pair.Key] = pair.Value;

        var result = await _actions.PreviewReplacementAsync(_albumId, _ripFolder, forced, _rips, ReplaceWholeAlbum);

        if (result.Preview is not { } chosenPreview)
            return preview;

        foreach (var pair in chosen)
            _forced[pair.Key] = pair.Value;

        return chosenPreview;
    }

    private void RememberReviews(ReplaceAlbumPlan plan)
    {
        foreach (var review in plan.Reviews)
            _reviews[review.Track.Id] = (review.Reason, review.Candidates);
    }

    private static int OrderOf(LibraryTrack track) => track.TrackNumber is > 0 ? track.TrackNumber.Value : int.MaxValue;

    private static int OrderOf(AfterTrackRow row, LibraryTrack track)
    {
        if (row.State == ERowState.Removed)
            return int.MaxValue;

        return int.TryParse(row.Number, out var number) && number > 0 ? number : OrderOf(track);
    }
}