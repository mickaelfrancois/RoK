using CleanArch.DevKit.Mediator.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class LibraryHealthViewModelTests
{
    private readonly FakeMediator _mediator = new(true);
    private readonly Mock<ILibraryHealthActions> _actions = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));

    public LibraryHealthViewModelTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _actions.SetupGet(a => a.CanMerge).Returns(true);
        _actions.Setup(a => a.AddAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.AddArtistPictureAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.MergeArtistsAsync(It.IsAny<ArtistMergeChoice>(), It.IsAny<ArtistMergeChoice>(), It.IsAny<bool>())).ReturnsAsync(true);
    }

    private LibraryHealthViewModel CreateViewModel()
    {
        return new LibraryHealthViewModel(_mediator, _actions.Object, _resources.Object, _time, NullLogger<LibraryHealthViewModel>.Instance);
    }

    private static DuplicateFile DuplicateFile(long id, long? albumId, bool best)
    {
        return new DuplicateFile(id, $"C:\\Music\\{id}.mp3", albumId, "Album", "MP3", false, 320, 8_000_000, 0, 0, best);
    }

    private static DuplicateGroup Group(string title, EDuplicateCategory category)
    {
        return new DuplicateGroup(title, 3, "Artist", category, [DuplicateFile(1, 10, true), DuplicateFile(2, 10, false)]);
    }

    private static LibraryHealthReport Report(
        IReadOnlyList<DuplicateGroup>? duplicates = null,
        IReadOnlyList<MissingCoverAlbum>? covers = null,
        IReadOnlyList<IncompleteTagItem>? tags = null,
        IReadOnlyList<ArtistWithoutPhoto>? photos = null,
        IReadOnlyList<ArtistNameGroup>? names = null)
    {
        return new LibraryHealthReport(
            new DateTimeOffset(2026, 12, 2, 9, 58, 0, TimeSpan.Zero),
            TimeSpan.FromSeconds(0.6),
            100,
            10,
            duplicates ?? [],
            covers ?? [],
            tags ?? [],
            photos ?? [],
            names ?? []);
    }

    private static IncompleteTagItem TrackTag(EIncompleteTagKind kind, long id)
    {
        return new IncompleteTagItem(kind, false, id, $"Track {id}", 10, "Album", "Artist", $"C:\\Music\\{id}.mp3");
    }

    private static IncompleteTagItem AlbumTag(EIncompleteTagKind kind, long id)
    {
        return new IncompleteTagItem(kind, true, null, null, id, $"Album {id}", "Artist", $"C:\\Music\\Album {id}");
    }

    private static ArtistNameGroup NameGroup(EArtistNameMatch match, string? firstPending = null)
    {
        return new ArtistNameGroup(match, [new ArtistNameEntry(1, "Beatles", 10, firstPending), new ArtistNameEntry(2, "The beatles", 3, null)]);
    }

    private static MissingCoverAlbum Cover(long id)
    {
        return new MissingCoverAlbum(id, $"Album {id}", $"C:\\Music\\Album {id}", 3, "Artist");
    }

    private void SetupReport(LibraryHealthReport report)
    {
        _mediator.Setup<GetLibraryHealthRequest, LibraryHealthReport>().Returns(report);
    }

    private async Task<LibraryHealthViewModel> AnalyzedAsync(LibraryHealthReport report)
    {
        SetupReport(report);
        var viewModel = CreateViewModel();

        await viewModel.AnalyzeAsync();

        return viewModel;
    }

    [Fact(DisplayName = "analysis_sends_only_the_read_request")]
    public async Task Analyze_SendsOnlyTheReadRequest()
    {
        // Arrange
        SetupReport(Report());
        var viewModel = CreateViewModel();

        // Act
        await viewModel.AnalyzeAsync();

        // Assert
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
        Assert.False(viewModel.IsBusy);
        Assert.False(viewModel.HasError);
    }

    [Fact(DisplayName = "default_view_is_duplicates_same_album")]
    public void Default_IsDuplicatesSameAlbum()
    {
        // Act
        var viewModel = CreateViewModel();

        // Assert
        Assert.Equal(ELibraryHealthSection.Duplicates, viewModel.SelectedSection);
        Assert.Equal(EDuplicateCategory.SameAlbum, viewModel.DuplicateFilter);
        Assert.Equal(EIncompleteTagKind.MissingTrackNumber, viewModel.TagFilter);
        Assert.Equal(EArtistFilter.Names, viewModel.ArtistFilter);
        Assert.True(viewModel.ShowDuplicates);
        Assert.False(viewModel.IsEmpty);
    }

    [Fact(DisplayName = "card_counts_match_report")]
    public async Task Cards_CountsMatchTheReport()
    {
        // Arrange
        var report = Report(
            duplicates: [Group("A", EDuplicateCategory.SameAlbum), Group("B", EDuplicateCategory.SameAlbum), Group("C", EDuplicateCategory.OtherAlbums)],
            covers: [Cover(1), Cover(2), Cover(3)],
            tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 1), TrackTag(EIncompleteTagKind.MissingTrackNumber, 2), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 3)],
            photos: [new ArtistWithoutPhoto(1, "A", 2), new ArtistWithoutPhoto(2, "B", 1)],
            names: [NameGroup(EArtistNameMatch.Probable), NameGroup(EArtistNameMatch.ToCheck), NameGroup(EArtistNameMatch.ToCheck)]);

        // Act
        var viewModel = await AnalyzedAsync(report);

        // Assert
        Assert.Equal(["2", "3", "3", "5"], viewModel.Cards.Select(card => card.Count));
        Assert.Equal(["2", "1", "0"], viewModel.DuplicatePills.Select(pill => pill.Count));
        Assert.Equal(2, viewModel.CurrentDuplicates.Count);
        Assert.Equal(3, viewModel.MissingCovers.Count);
    }

    [Fact(DisplayName = "last_run_text_is_built_from_the_report")]
    public async Task LastRunText_IsBuiltFromTheReport()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.LastRun)).Returns("run {0}|{1}|{2}|{3}");
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.AgoMinutes)).Returns("{0} min");

        // Act
        var viewModel = await AnalyzedAsync(Report());

        // Assert
        Assert.StartsWith("run 2 min|", viewModel.LastRunText);
    }

    [Fact(DisplayName = "selecting_a_card_switches_section")]
    public async Task SelectingACard_SwitchesSection()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1)]));

        // Act
        viewModel.Cards[1].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(ELibraryHealthSection.Covers, viewModel.SelectedSection);
        Assert.True(viewModel.ShowCovers);
        Assert.False(viewModel.ShowDuplicates);
        Assert.True(viewModel.Cards[1].IsSelected);
        Assert.False(viewModel.Cards[0].IsSelected);
    }

    [Fact(DisplayName = "selecting_a_pill_switches_list")]
    public async Task SelectingAPill_SwitchesTheList()
    {
        // Arrange
        var report = Report(
            duplicates: [Group("A", EDuplicateCategory.SameAlbum), Group("B", EDuplicateCategory.BestOfLiveCompilation), Group("C", EDuplicateCategory.BestOfLiveCompilation)],
            tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 1), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 2), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 3)]);
        var viewModel = await AnalyzedAsync(report);

        // Act
        viewModel.DuplicatePills[2].SelectCommand.Execute(null);
        viewModel.TagPills[1].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(["B", "C"], viewModel.CurrentDuplicates.Select(group => group.Title));
        Assert.Equal(["Album 2", "Album 3"], viewModel.CurrentIncompleteTags.Select(row => row.Album));
        Assert.All(viewModel.CurrentIncompleteTags, row => Assert.Equal(EIncompleteTagKind.MissingAlbumYear, row.Kind));
        Assert.True(viewModel.DuplicatePills[2].IsSelected);
        Assert.False(viewModel.DuplicatePills[0].IsSelected);
    }

    [Fact(DisplayName = "empty_list_exposes_empty_state")]
    public async Task EmptyList_ExposesTheEmptyState()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 1)]));

        // Act
        viewModel.Cards[2].SelectCommand.Execute(null);
        viewModel.TagPills[2].SelectCommand.Execute(null);

        // Assert
        Assert.True(viewModel.IsEmpty);
        Assert.Equal(LibraryHealthTextKeys.EmptyGenre, viewModel.EmptyText);
        Assert.Equal("0", viewModel.TagPills[2].Count);
    }

    [Fact(DisplayName = "icon_only_controls_expose_an_accessible_name")]
    public async Task IconOnlyControls_ExposeAccessibleNames()
    {
        // Arrange
        var report = Report(
            duplicates: [Group("Title", EDuplicateCategory.SameAlbum)],
            covers: [Cover(1)],
            photos: [new ArtistWithoutPhoto(1, "A", 2)]);

        // Act
        var viewModel = await AnalyzedAsync(report);

        // Assert
        Assert.Equal(LibraryHealthTextKeys.PlayAction, viewModel.CurrentDuplicates[0].Files[0].PlayText);
        Assert.Equal(LibraryHealthTextKeys.CoverMissing, viewModel.MissingCovers[0].MissingText);
        Assert.Equal(LibraryHealthTextKeys.PhotoMissing, viewModel.ArtistsWithoutPhoto[0].MissingText);
    }

    [Fact(DisplayName = "album_leaves_list_after_picture_added")]
    public async Task PictureAdded_AlbumLeavesTheList()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1), Cover(2)]));
        var first = viewModel.MissingCovers[0];

        // Act
        await first.AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.DoesNotContain(first, viewModel.MissingCovers);
        Assert.Single(viewModel.MissingCovers);
        Assert.Equal("1", viewModel.Cards[1].Count);
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
    }

    [Fact(DisplayName = "artist_leaves_list_after_photo_added")]
    public async Task PhotoAdded_ArtistLeavesTheList()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(photos: [new ArtistWithoutPhoto(1, "A", 2), new ArtistWithoutPhoto(2, "B", 1)]));

        // Act
        await viewModel.ArtistsWithoutPhoto[0].AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.Single(viewModel.ArtistsWithoutPhoto);
        Assert.Equal("1", viewModel.ArtistPills[1].Count);
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
        _actions.Verify(a => a.AddArtistPictureAsync(1, "A"), Times.Once);
    }

    [Fact(DisplayName = "cancelled_picture_pick_keeps_album")]
    public async Task CancelledPick_KeepsTheAlbum()
    {
        // Arrange
        _actions.Setup(a => a.AddAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(false);
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1), Cover(2)]));

        // Act
        await viewModel.MissingCovers[0].AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, viewModel.MissingCovers.Count);
        Assert.Equal("2", viewModel.Cards[1].Count);
    }

    [Fact(DisplayName = "successful_merge_triggers_reanalysis")]
    public async Task SuccessfulMerge_TriggersReanalysis()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));

        // Act
        await viewModel.ArtistNameGroups[0].MergeCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, _mediator.Sent<GetLibraryHealthRequest>().Count);
        _actions.Verify(a => a.MergeArtistsAsync(new ArtistMergeChoice(1, "Beatles"), new ArtistMergeChoice(2, "The beatles"), false), Times.Once);
    }

    [Fact(DisplayName = "declined_merge_does_not_reanalyze")]
    public async Task DeclinedMerge_DoesNotReanalyze()
    {
        // Arrange
        _actions.Setup(a => a.MergeArtistsAsync(It.IsAny<ArtistMergeChoice>(), It.IsAny<ArtistMergeChoice>(), It.IsAny<bool>())).ReturnsAsync(false);
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));

        // Act
        await viewModel.ArtistNameGroups[0].MergeCommand.ExecuteAsync(null);

        // Assert
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
    }

    [Fact(DisplayName = "merge_command_disabled_when_merge_not_allowed")]
    public async Task MergeCommand_DisabledWhenMergeIsNotAllowed()
    {
        // Arrange
        _actions.SetupGet(a => a.CanMerge).Returns(false);
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));

        // Act
        var canExecute = viewModel.ArtistNameGroups[0].MergeCommand.CanExecute(null);

        // Assert
        Assert.False(canExecute);
        Assert.False(viewModel.CanMerge);
        Assert.Equal(LibraryHealthTextKeys.MergeDisabled, viewModel.ArtistNameGroups[0].MergeTooltip);
    }

    [Fact(DisplayName = "merge_tooltip_is_null_when_merge_is_possible")]
    public async Task MergeTooltip_WhenMergeIsPossible_IsNull()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));

        // Assert
        Assert.Null(viewModel.ArtistNameGroups[0].MergeTooltip);
        Assert.True(viewModel.ArtistNameGroups[0].MergeCommand.CanExecute(null));
    }

    [Fact(DisplayName = "merge_command_disabled_when_a_rename_is_pending")]
    public async Task MergeCommand_DisabledWhenARenameIsPending()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable, firstPending: "Old name")]));

        // Act
        var canExecute = viewModel.ArtistNameGroups[0].MergeCommand.CanExecute(null);

        // Assert
        Assert.False(canExecute);
        Assert.Equal(LibraryHealthTextKeys.MergePending, viewModel.ArtistNameGroups[0].MergeTooltip);
    }

    [Fact(DisplayName = "rerun_while_busy_is_disabled")]
    public async Task Rerun_WhileBusy_IsDisabled()
    {
        // Arrange
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        _mediator.Setup<GetLibraryHealthRequest, LibraryHealthReport>().Returns(_ => Blocked(started, release, Report()));
        var viewModel = CreateViewModel();

        // Act
        var run = viewModel.AnalyzeAsync();
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
        var duringRun = viewModel.AnalyzeCommand.CanExecute(null);
        release.Set();
        await run;

        // Assert
        Assert.False(duringRun);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.AnalyzeCommand.CanExecute(null));
    }

    [Fact(DisplayName = "stale_run_does_not_overwrite_newer_result")]
    public async Task StaleRun_DoesNotOverwriteANewerResult()
    {
        // Arrange
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var stale = Report(covers: [Cover(1), Cover(2), Cover(3)]);
        var fresh = Report(covers: [Cover(9)]);
        var calls = 0;
        _mediator.Setup<GetLibraryHealthRequest, LibraryHealthReport>().Returns(_ => Interlocked.Increment(ref calls) == 1 ? Blocked(started, release, stale) : fresh);
        var viewModel = CreateViewModel();

        // Act
        var first = viewModel.AnalyzeAsync();
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
        await viewModel.AnalyzeAsync();
        release.Set();
        await first;

        // Assert
        Assert.Single(viewModel.MissingCovers);
        Assert.Equal(9, viewModel.MissingCovers[0].AlbumId);
        Assert.False(viewModel.IsBusy);
    }

    [Fact(DisplayName = "cancel_stops_pending_analysis")]
    public async Task Cancel_StopsThePendingAnalysis()
    {
        // Arrange
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        _mediator.Setup<GetLibraryHealthRequest, LibraryHealthReport>().Returns(_ => Blocked(started, release, Report(covers: [Cover(1)])));
        var viewModel = CreateViewModel();
        var run = viewModel.AnalyzeAsync();
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));

        // Act
        viewModel.Cancel();
        release.Set();
        await run;

        // Assert
        Assert.Empty(viewModel.MissingCovers);
        Assert.Equal(string.Empty, viewModel.LastRunText);
        Assert.False(viewModel.IsBusy);
    }

    [Fact(DisplayName = "cancel_then_cancel_again_and_rerun_do_not_throw")]
    public async Task Cancel_CalledTwiceThenRerun_DoesNotThrow()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1)]));

        // Act
        viewModel.Cancel();
        viewModel.Cancel();
        await viewModel.AnalyzeAsync();

        // Assert
        Assert.Single(viewModel.MissingCovers);
        Assert.False(viewModel.IsBusy);
    }

    [Fact(DisplayName = "cancel_during_run_then_rerun_applies_only_the_new_result")]
    public async Task Cancel_DuringRun_ThenRerun_AppliesOnlyTheNewResult()
    {
        // Arrange
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var calls = 0;
        _mediator.Setup<GetLibraryHealthRequest, LibraryHealthReport>().Returns(_ => Interlocked.Increment(ref calls) == 1 ? Blocked(started, release, Report(covers: [Cover(1), Cover(2)])) : Report(covers: [Cover(9)]));
        var viewModel = CreateViewModel();
        var first = viewModel.AnalyzeAsync();
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));

        // Act
        viewModel.Cancel();
        await viewModel.AnalyzeAsync();
        release.Set();
        await first;

        // Assert
        Assert.Single(viewModel.MissingCovers);
        Assert.Equal(9, viewModel.MissingCovers[0].AlbumId);
    }

    [Fact(DisplayName = "last_run_text_follows_the_clock_after_the_analysis")]
    public async Task LastRunText_FollowsTheClock()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.LastRun)).Returns("run {0}");
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.AgoMinutes)).Returns("{0} min");
        var viewModel = await AnalyzedAsync(Report());
        Assert.Equal("run 2 min", viewModel.LastRunText);

        // Act
        _time.Advance(TimeSpan.FromMinutes(5));
        viewModel.RefreshLastRunText();

        // Assert
        Assert.Equal("run 7 min", viewModel.LastRunText);
    }

    [Fact(DisplayName = "last_run_text_stays_empty_before_any_analysis")]
    public void RefreshLastRunText_BeforeAnyAnalysis_StaysEmpty()
    {
        // Arrange
        var viewModel = CreateViewModel();

        // Act
        viewModel.RefreshLastRunText();

        // Assert
        Assert.Equal(string.Empty, viewModel.LastRunText);
    }

    [Fact(DisplayName = "failed_analysis_exposes_an_error")]
    public async Task FailedAnalysis_ExposesAnError()
    {
        // Arrange
        _mediator.Setup<GetLibraryHealthRequest, LibraryHealthReport>().Throws(new InvalidOperationException("boom"));
        var viewModel = CreateViewModel();

        // Act
        await viewModel.AnalyzeAsync();

        // Assert
        Assert.True(viewModel.HasError);
        Assert.False(viewModel.IsBusy);
    }

    [Fact(DisplayName = "row_actions_call_navigation_play_and_folder")]
    public async Task RowActions_CallNavigationPlayAndFolder()
    {
        // Arrange
        _actions.Setup(a => a.PlayTrackAsync(It.IsAny<long>())).ReturnsAsync(true);
        _actions.Setup(a => a.RevealFileAsync(It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.OpenAlbumFolderAsync(It.IsAny<string>())).ReturnsAsync(true);
        var report = Report(
            duplicates: [Group("A", EDuplicateCategory.SameAlbum)],
            covers: [Cover(7)],
            tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 5), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 8)],
            photos: [new ArtistWithoutPhoto(4, "Solo", 2)],
            names: [NameGroup(EArtistNameMatch.ToCheck)]);
        var viewModel = await AnalyzedAsync(report);
        var file = viewModel.CurrentDuplicates[0].Files[0];
        var trackRow = viewModel.CurrentIncompleteTags[0];
        viewModel.TagPills[1].SelectCommand.Execute(null);
        var albumRow = viewModel.CurrentIncompleteTags[0];

        // Act
        await file.PlayCommand.ExecuteAsync(null);
        file.OpenAlbumCommand.Execute(null);
        await file.OpenFolderCommand.ExecuteAsync(null);
        viewModel.CurrentDuplicates[0].OpenArtistCommand.Execute(null);
        trackRow.OpenCommand.Execute(null);
        await trackRow.OpenFolderCommand.ExecuteAsync(null);
        albumRow.OpenCommand.Execute(null);
        await albumRow.OpenFolderCommand.ExecuteAsync(null);
        viewModel.MissingCovers[0].OpenAlbumCommand.Execute(null);
        await viewModel.MissingCovers[0].OpenFolderCommand.ExecuteAsync(null);
        viewModel.ArtistsWithoutPhoto[0].OpenArtistCommand.Execute(null);
        viewModel.ArtistNameGroups[0].Names[1].OpenCommand.Execute(null);

        // Assert
        _actions.Verify(a => a.PlayTrackAsync(1), Times.Once);
        _actions.Verify(a => a.OpenAlbum(10), Times.Once);
        _actions.Verify(a => a.RevealFileAsync("C:\\Music\\1.mp3"), Times.Once);
        _actions.Verify(a => a.OpenArtist(3), Times.Once);
        _actions.Verify(a => a.OpenTrack(5), Times.Once);
        _actions.Verify(a => a.RevealFileAsync("C:\\Music\\5.mp3"), Times.Once);
        _actions.Verify(a => a.OpenAlbum(8), Times.Once);
        _actions.Verify(a => a.OpenAlbumFolderAsync("C:\\Music\\Album 8"), Times.Once);
        _actions.Verify(a => a.OpenAlbum(7), Times.Once);
        _actions.Verify(a => a.OpenAlbumFolderAsync("C:\\Music\\Album 7"), Times.Once);
        _actions.Verify(a => a.OpenArtist(4), Times.Once);
        _actions.Verify(a => a.OpenArtist(2), Times.Once);
    }

    private static LibraryHealthReport Blocked(ManualResetEventSlim started, ManualResetEventSlim release, LibraryHealthReport report)
    {
        started.Set();
        release.Wait(TimeSpan.FromSeconds(10));

        return report;
    }
}