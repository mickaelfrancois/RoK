using CleanArch.DevKit.Mediator.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Options;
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
        _actions.Setup(a => a.AddAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(EPictureSaveResult.Saved);
        _actions.Setup(a => a.AddArtistPictureAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(EPictureSaveResult.Saved);
        _actions.Setup(a => a.MergeArtistsAsync(It.IsAny<ArtistMergeChoice>(), It.IsAny<ArtistMergeChoice>(), It.IsAny<bool>())).ReturnsAsync(true);
    }

    private LibraryHealthViewModel CreateViewModel()
    {
        return new LibraryHealthViewModel(_mediator, _actions.Object, _resources.Object, _time, NullLogger<LibraryHealthViewModel>.Instance, Microsoft.Extensions.Options.Options.Create(new FeatureOptions()));
    }

    private static DuplicateFile DuplicateFile(long id, long? albumId, bool best)
    {
        return new DuplicateFile(id, $"C:\\Music\\{id}.mp3", albumId, "Album", "MP3", false, 320, 8_000_000, 0, 0, best);
    }

    private static DuplicateGroup Group(string title)
    {
        return new DuplicateGroup(title, 3, "Artist", [DuplicateFile(1, 10, true), DuplicateFile(2, 10, false)]);
    }

    private static LibraryHealthReport Report(
        IReadOnlyList<DuplicateGroup>? duplicates = null,
        IReadOnlyList<MissingCoverAlbum>? covers = null,
        IReadOnlyList<IncompleteTagItem>? tags = null,
        IReadOnlyList<ArtistWithoutPhoto>? photos = null,
        IReadOnlyList<ArtistNameGroup>? names = null,
        IReadOnlyList<MovedAlbumFolder>? folders = null,
        IReadOnlyList<AlbumTrackCountMismatch>? trackCounts = null,
        IReadOnlyList<PlaylistWithMissingTracks>? playlists = null,
        IReadOnlyList<MissingTrackFile>? files = null,
        IReadOnlyList<LowQualityAlbum>? quality = null)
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
            names ?? [],
            folders ?? [],
            trackCounts ?? [],
            playlists ?? [],
            files ?? [],
            quality ?? []);
    }

    private static MovedAlbumFolder Moved(long id, string? newFolder)
    {
        return new MovedAlbumFolder(id, $"Album {id}", "Artist", $"C:\\Music\\Old {id}", newFolder);
    }

    private static AlbumTrackCountMismatch Mismatch(long id)
    {
        return new AlbumTrackCountMismatch(id, $"Album {id}", "Artist", $"D:\\Music\\Album {id}", 14, 17);
    }

    private static PlaylistWithMissingTracks Orphans(long id)
    {
        return new PlaylistWithMissingTracks(id, $"Playlist {id}", 3);
    }

    private static MissingTrackFile Missing(long id)
    {
        return new MissingTrackFile(id, $"Track {id}", "Artist", 10, "Album", $"D:\\Music\\{id}.mp3");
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

    [Fact(DisplayName = "default_view_is_duplicates")]
    public void Default_IsDuplicates()
    {
        // Act
        var viewModel = CreateViewModel();

        // Assert
        Assert.Equal(ELibraryHealthSection.Duplicates, viewModel.SelectedSection);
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
            duplicates: [Group("A"), Group("B"), Group("C")],
            covers: [Cover(1), Cover(2), Cover(3)],
            tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 1), TrackTag(EIncompleteTagKind.MissingTrackNumber, 2), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 3)],
            photos: [new ArtistWithoutPhoto(1, "A", 2), new ArtistWithoutPhoto(2, "B", 1)],
            names: [NameGroup(EArtistNameMatch.Probable), NameGroup(EArtistNameMatch.ToCheck), NameGroup(EArtistNameMatch.ToCheck)]);

        // Act
        var viewModel = await AnalyzedAsync(report);

        // Assert
        Assert.Equal(["3", "0", "3", "3", "5", "0"], viewModel.Cards.Select(card => card.Count));
        Assert.Equal(LibraryHealthTextKeys.CardDuplicatesHint, viewModel.Cards[0].Hint);
        Assert.Equal(["A", "B", "C"], viewModel.CurrentDuplicates.Select(group => group.Title));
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
        viewModel.Cards[2].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(ELibraryHealthSection.Covers, viewModel.SelectedSection);
        Assert.True(viewModel.ShowCovers);
        Assert.False(viewModel.ShowDuplicates);
        Assert.True(viewModel.Cards[2].IsSelected);
        Assert.False(viewModel.Cards[0].IsSelected);
    }

    [Fact(DisplayName = "selecting_a_pill_switches_list")]
    public async Task SelectingAPill_SwitchesTheList()
    {
        // Arrange
        var report = Report(
            tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 1), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 2), AlbumTag(EIncompleteTagKind.MissingAlbumYear, 3)]);
        var viewModel = await AnalyzedAsync(report);

        // Act
        viewModel.TagPills[1].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(["Album 2", "Album 3"], viewModel.CurrentIncompleteTags.Select(row => row.Album));
        Assert.All(viewModel.CurrentIncompleteTags, row => Assert.Equal(EIncompleteTagKind.MissingAlbumYear, row.Kind));
        Assert.True(viewModel.TagPills[1].IsSelected);
        Assert.False(viewModel.TagPills[0].IsSelected);
    }

    [Fact(DisplayName = "empty_list_exposes_empty_state")]
    public async Task EmptyList_ExposesTheEmptyState()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(tags: [TrackTag(EIncompleteTagKind.MissingTrackNumber, 1)]));

        // Act
        viewModel.Cards[3].SelectCommand.Execute(null);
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
            duplicates: [Group("Title")],
            covers: [Cover(1)],
            photos: [new ArtistWithoutPhoto(1, "A", 2)]);

        // Act
        var viewModel = await AnalyzedAsync(report);

        // Assert
        Assert.Equal(LibraryHealthTextKeys.PlayAction, viewModel.CurrentDuplicates[0].Files[0].PlayText);
        Assert.Equal(LibraryHealthTextKeys.CoverMissing, viewModel.MissingCovers[0].MissingText);
        Assert.Equal(LibraryHealthTextKeys.PhotoMissing, viewModel.ArtistsWithoutPhoto[0].MissingText);
    }

    [Fact(DisplayName = "album_stays_in_list_and_shows_picture_after_picture_added")]
    public async Task PictureAdded_AlbumStaysAndShowsThePicture()
    {
        // Arrange
        _actions.Setup(a => a.GetAlbumPicturePath(@"C:\Music\Album 1")).Returns(@"C:\Music\Album 1\cover.jpg");
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1), Cover(2)]));
        var first = viewModel.MissingCovers[0];

        // Act
        await first.AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, viewModel.MissingCovers.Count);
        Assert.True(first.HasPicture);
        Assert.Equal(@"C:\Music\Album 1\cover.jpg", first.PicturePath);
        Assert.Equal("1", viewModel.Cards[2].Count);
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
    }

    [Fact(DisplayName = "second_picture_reloads_the_card")]
    public async Task SecondPicture_ChangesTheVersion()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1)]));
        var first = viewModel.MissingCovers[0];
        await first.AddPictureCommand.ExecuteAsync(null);
        var version = first.PictureVersion;

        // Act
        await first.AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.NotEqual(version, first.PictureVersion);
        Assert.Equal("0", viewModel.Cards[2].Count);
    }

    [Fact(DisplayName = "artist_stays_in_list_and_shows_photo_after_photo_added")]
    public async Task PhotoAdded_ArtistStaysAndShowsThePhoto()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(photos: [new ArtistWithoutPhoto(1, "A", 2), new ArtistWithoutPhoto(2, "B", 1)]));

        // Act
        await viewModel.ArtistsWithoutPhoto[0].AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, viewModel.ArtistsWithoutPhoto.Count);
        Assert.True(viewModel.ArtistsWithoutPhoto[0].HasPicture);
        Assert.Equal("1", viewModel.ArtistPills[1].Count);
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
        _actions.Verify(a => a.AddArtistPictureAsync(1, "A"), Times.Once);
    }

    [Fact(DisplayName = "cancelled_picture_pick_keeps_album")]
    public async Task CancelledPick_KeepsTheAlbum()
    {
        // Arrange
        _actions.Setup(a => a.AddAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(EPictureSaveResult.Cancelled);
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1), Cover(2)]));

        // Act
        await viewModel.MissingCovers[0].AddPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, viewModel.MissingCovers.Count);
        Assert.Equal("2", viewModel.Cards[2].Count);
    }

    [Fact(DisplayName = "cover_shows_picture_after_api_search_downloaded_it")]
    public async Task ApiSearchDownloaded_CoverShowsThePicture()
    {
        // Arrange
        _actions.Setup(a => a.SearchAlbumPictureAsync(1, "C:\\Music\\Album 1", "Album 1", "Artist")).ReturnsAsync(EPictureSaveResult.Saved);
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1), Cover(2)]));

        // Act
        await viewModel.MissingCovers[0].SearchPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.True(viewModel.MissingCovers[0].HasPicture);
        Assert.Equal("1", viewModel.Cards[2].Count);
    }

    [Fact(DisplayName = "cover_stays_in_list_when_api_search_opened_browser")]
    public async Task ApiSearchOpenedBrowser_CoverStaysInTheList()
    {
        // Arrange
        _actions.Setup(a => a.SearchAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(EPictureSaveResult.BrowserOpened);
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1), Cover(2)]));

        // Act
        await viewModel.MissingCovers[0].SearchPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.False(viewModel.MissingCovers[0].HasPicture);
        Assert.Equal("2", viewModel.Cards[2].Count);
    }

    [Fact(DisplayName = "artist_shows_photo_after_api_search_downloaded_it")]
    public async Task ApiSearchDownloaded_ArtistShowsThePhoto()
    {
        // Arrange
        _actions.Setup(a => a.SearchArtistPictureAsync(1, "A")).ReturnsAsync(EPictureSaveResult.Saved);
        var viewModel = await AnalyzedAsync(Report(photos: [new ArtistWithoutPhoto(1, "A", 2), new ArtistWithoutPhoto(2, "B", 1)]));

        // Act
        await viewModel.ArtistsWithoutPhoto[0].SearchPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.True(viewModel.ArtistsWithoutPhoto[0].HasPicture);
        Assert.Equal("1", viewModel.ArtistPills[1].Count);
    }

    [Fact(DisplayName = "browser_opened_shows_a_drag_hint_on_the_card")]
    public async Task BrowserOpened_ShowsTheHint()
    {
        // Arrange
        _actions.Setup(a => a.SearchAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(EPictureSaveResult.BrowserOpened);
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1)]));
        var card = viewModel.MissingCovers[0];

        // Act
        await card.SearchPictureCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(LibraryHealthTextKeys.StatusBrowserOpened, card.StatusText);
        Assert.True(card.HasStatus);
        Assert.False(card.IsBusy);
    }

    [Fact(DisplayName = "missing_album_folder_is_reported_on_the_card")]
    public async Task FolderMissing_IsReported()
    {
        // Arrange
        _actions.Setup(a => a.SaveDroppedAlbumPictureAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<DroppedPicture>())).ReturnsAsync(EPictureSaveResult.FolderMissing);
        var viewModel = await AnalyzedAsync(Report(covers: [Cover(1)]));
        var card = viewModel.MissingCovers[0];

        // Act
        await card.DropPictureCommand.ExecuteAsync(new DroppedPicture([1], null, "Bitmap"));

        // Assert
        Assert.Equal(LibraryHealthTextKeys.StatusFolderMissing, card.StatusText);
        Assert.False(card.HasPicture);
        Assert.Equal("1", viewModel.Cards[2].Count);
    }

    [Fact(DisplayName = "card_is_busy_while_the_search_runs")]
    public async Task Search_SetsBusyWhileRunning()
    {
        // Arrange
        var pending = new TaskCompletionSource<EPictureSaveResult>();
        _actions.Setup(a => a.SearchArtistPictureAsync(It.IsAny<long>(), It.IsAny<string>())).Returns(pending.Task);
        var viewModel = await AnalyzedAsync(Report(photos: [new ArtistWithoutPhoto(1, "A", 2)]));
        var card = viewModel.ArtistsWithoutPhoto[0];

        // Act
        var running = card.SearchPictureCommand.ExecuteAsync(null);
        var busyWhileRunning = card.IsBusy;
        pending.SetResult(EPictureSaveResult.Saved);
        await running;

        // Assert
        Assert.True(busyWhileRunning);
        Assert.False(card.IsBusy);
        Assert.True(card.HasPicture);
    }

    [Fact(DisplayName = "empty_drop_is_reported_on_the_card")]
    public async Task NothingDropped_IsReported()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(photos: [new ArtistWithoutPhoto(1, "A", 2)]));
        var card = viewModel.ArtistsWithoutPhoto[0];

        // Act
        card.ReportNothingDropped();

        // Assert
        Assert.Equal(LibraryHealthTextKeys.StatusNothingDropped, card.StatusText);
    }

    [Fact(DisplayName = "consistency_card_sums_every_kind_of_issue")]
    public async Task ConsistencyCard_SumsEveryKind()
    {
        // Act
        var viewModel = await AnalyzedAsync(Report(
            folders: [Moved(1, "D:\\New\\1"), Moved(2, null)],
            trackCounts: [Mismatch(3)],
            playlists: [Orphans(8)],
            files: [Missing(20)]));

        // Assert
        Assert.Equal("5", viewModel.Cards[5].Count);
        Assert.Equal(["2", "1", "1", "1"], viewModel.ConsistencyPills.Select(pill => pill.Count));
        Assert.Equal(2, viewModel.CurrentConsistencyIssues.Count);
        Assert.True(viewModel.CurrentConsistencyIssues[0].CanFix);
        Assert.False(viewModel.CurrentConsistencyIssues[1].CanFix);
        Assert.False(viewModel.CurrentConsistencyIssues[1].FixCommand.CanExecute(null));
    }

    [Fact(DisplayName = "pill_lists_only_its_kind_of_issue")]
    public async Task ConsistencyPill_ListsItsKind()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(folders: [Moved(1, "D:\\New\\1")], trackCounts: [Mismatch(3), Mismatch(4)]));

        // Act
        viewModel.ConsistencyPills[1].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(EConsistencyFilter.TrackCounts, viewModel.ConsistencyFilter);
        Assert.Equal([3L, 4L], viewModel.CurrentConsistencyIssues.Select(issue => issue.Id));
        Assert.True(viewModel.ConsistencyPills[1].IsSelected);
        Assert.False(viewModel.ConsistencyPills[0].IsSelected);
    }

    [Fact(DisplayName = "fixed_folder_stays_listed_and_leaves_the_count")]
    public async Task FixedFolder_StaysAndLeavesTheCount()
    {
        // Arrange
        _actions.Setup(a => a.RelocateAlbumFolderAsync(1, "D:\\New\\1")).ReturnsAsync(true);
        var viewModel = await AnalyzedAsync(Report(folders: [Moved(1, "D:\\New\\1"), Moved(2, "D:\\New\\2")]));
        var row = viewModel.CurrentConsistencyIssues[0];

        // Act
        await row.FixCommand.ExecuteAsync(null);

        // Assert
        Assert.True(row.IsFixed);
        Assert.Equal(LibraryHealthTextKeys.FolderFixed, row.StatusText);
        Assert.False(row.FixCommand.CanExecute(null));
        Assert.Equal(2, viewModel.CurrentConsistencyIssues.Count);
        Assert.Equal("1", viewModel.Cards[5].Count);
    }

    [Fact(DisplayName = "failed_fix_is_reported")]
    public async Task FailedFix_IsReported()
    {
        // Arrange
        _actions.Setup(a => a.RelocateAlbumFolderAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(false);
        var viewModel = await AnalyzedAsync(Report(folders: [Moved(1, "D:\\New\\1")]));
        var row = viewModel.CurrentConsistencyIssues[0];

        // Act
        await row.FixCommand.ExecuteAsync(null);

        // Assert
        Assert.False(row.IsFixed);
        Assert.Equal(LibraryHealthTextKeys.FixFailed, row.StatusText);
        Assert.Equal("1", viewModel.Cards[5].Count);
    }

    [Theory(DisplayName = "consistency_section_help_and_empty_text_follow_the_pill")]
    [InlineData(0, LibraryHealthTextKeys.HelpFolders, LibraryHealthTextKeys.EmptyFolders)]
    [InlineData(1, LibraryHealthTextKeys.HelpTrackCounts, LibraryHealthTextKeys.EmptyTrackCounts)]
    [InlineData(2, LibraryHealthTextKeys.HelpPlaylists, LibraryHealthTextKeys.EmptyPlaylists)]
    [InlineData(3, LibraryHealthTextKeys.HelpMissingFiles, LibraryHealthTextKeys.EmptyMissingFiles)]
    public async Task ConsistencySection_TextsFollowThePill(int pill, string help, string empty)
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report());

        // Act
        viewModel.Cards[5].SelectCommand.Execute(null);
        viewModel.ConsistencyPills[pill].SelectCommand.Execute(null);

        // Assert
        Assert.True(viewModel.ShowConsistency);
        Assert.False(viewModel.ShowArtists);
        Assert.Equal(help, viewModel.HelpText);
        Assert.Equal(empty, viewModel.EmptyText);
        Assert.True(viewModel.IsEmpty);
    }

    [Fact(DisplayName = "fix_all_recounts_every_album_in_one_request")]
    public async Task FixAll_RecountsEveryAlbumAtOnce()
    {
        // Arrange
        _actions.Setup(a => a.RecountAlbumTracksAsync(It.IsAny<IReadOnlyList<long>>())).ReturnsAsync(true);
        var viewModel = await AnalyzedAsync(Report(trackCounts: [Mismatch(3), Mismatch(4)]));
        viewModel.ConsistencyPills[1].SelectCommand.Execute(null);

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.RecountAlbumTracksAsync(It.Is<IReadOnlyList<long>>(ids => ids.SequenceEqual(new long[] { 3, 4 }))), Times.Once);
        Assert.All(viewModel.CurrentConsistencyIssues, issue => Assert.True(issue.IsFixed));
        Assert.Equal("0", viewModel.Cards[5].Count);
        Assert.False(viewModel.FixAllCommand.CanExecute(null));
    }

    [Fact(DisplayName = "fix_all_moves_only_the_folders_that_can_be_fixed")]
    public async Task FixAll_MovesOnlyFixableFolders()
    {
        // Arrange
        _actions.Setup(a => a.RelocateAlbumFolderAsync(It.IsAny<long>(), It.IsAny<string>())).ReturnsAsync(true);
        var viewModel = await AnalyzedAsync(Report(folders: [Moved(1, "D:\\New\\1"), Moved(2, null), Moved(3, "D:\\New\\3")]));

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.RelocateAlbumFolderAsync(1, "D:\\New\\1"), Times.Once);
        _actions.Verify(a => a.RelocateAlbumFolderAsync(3, "D:\\New\\3"), Times.Once);
        _actions.Verify(a => a.RelocateAlbumFolderAsync(2, It.IsAny<string>()), Times.Never);
        Assert.Equal("1", viewModel.Cards[5].Count);
    }

    [Fact(DisplayName = "fix_all_cleans_every_playlist_in_one_request")]
    public async Task FixAll_CleansEveryPlaylistAtOnce()
    {
        // Arrange
        _actions.Setup(a => a.RemoveMissingPlaylistEntriesAsync(It.IsAny<IReadOnlyList<long>>())).ReturnsAsync(true);
        var viewModel = await AnalyzedAsync(Report(playlists: [Orphans(8), Orphans(9)]));
        viewModel.ConsistencyPills[2].SelectCommand.Execute(null);

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.RemoveMissingPlaylistEntriesAsync(It.Is<IReadOnlyList<long>>(ids => ids.SequenceEqual(new long[] { 8, 9 }))), Times.Once);
        Assert.All(viewModel.CurrentConsistencyIssues, issue => Assert.True(issue.IsFixed));
    }

    [Fact(DisplayName = "cancelled_confirmation_removes_no_track")]
    public async Task MissingFiles_CancelledConfirmation_RemovesNothing()
    {
        // Arrange
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);
        var viewModel = await AnalyzedAsync(Report(files: [Missing(20), Missing(21)]));
        viewModel.ConsistencyPills[3].SelectCommand.Execute(null);

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);
        await viewModel.CurrentConsistencyIssues[0].FixCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Exactly(2));
        _actions.Verify(a => a.RemoveMissingTracksAsync(It.IsAny<IReadOnlyList<long>>()), Times.Never);
        Assert.All(viewModel.CurrentConsistencyIssues, issue =>
        {
            Assert.False(issue.IsFixed);
            Assert.False(issue.HasStatus);
        });
        Assert.Equal("2", viewModel.Cards[5].Count);
    }

    [Fact(DisplayName = "confirmed_removal_fixes_every_missing_file")]
    public async Task MissingFiles_ConfirmedRemoval_FixesEveryRow()
    {
        // Arrange
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.RemoveMissingTracksAsync(It.IsAny<IReadOnlyList<long>>())).ReturnsAsync(2);
        var viewModel = await AnalyzedAsync(Report(files: [Missing(20), Missing(21)]));
        viewModel.ConsistencyPills[3].SelectCommand.Execute(null);

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.ConfirmAsync(LibraryHealthTextKeys.ConfirmRemoveTitle, LibraryHealthTextKeys.ConfirmRemoveText, LibraryHealthTextKeys.ConfirmRemoveButton, LibraryHealthTextKeys.CancelButton), Times.Once);
        _actions.Verify(a => a.RemoveMissingTracksAsync(It.Is<IReadOnlyList<long>>(ids => ids.SequenceEqual(new long[] { 20, 21 }))), Times.Once);
        Assert.All(viewModel.CurrentConsistencyIssues, issue => Assert.True(issue.IsFixed));
        Assert.Equal("0", viewModel.Cards[5].Count);
    }

    [Fact(DisplayName = "partial_removal_runs_the_analysis_again_instead_of_showing_fixed")]
    public async Task MissingFiles_PartialRemoval_Reanalyzes()
    {
        // Arrange
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.RemoveMissingTracksAsync(It.IsAny<IReadOnlyList<long>>())).ReturnsAsync(1);
        var viewModel = await AnalyzedAsync(Report(files: [Missing(20), Missing(21)]));
        viewModel.ConsistencyPills[3].SelectCommand.Execute(null);
        SetupReport(Report(files: [Missing(21)]));

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, _mediator.Sent<GetLibraryHealthRequest>().Count());
        var row = Assert.Single(viewModel.CurrentConsistencyIssues);
        Assert.Equal(21, row.Id);
        Assert.False(row.IsFixed);
        Assert.False(row.HasStatus);
    }

    [Fact(DisplayName = "failed_removal_is_reported_on_every_row")]
    public async Task MissingFiles_FailedRemoval_IsReported()
    {
        // Arrange
        _actions.Setup(a => a.ConfirmAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        _actions.Setup(a => a.RemoveMissingTracksAsync(It.IsAny<IReadOnlyList<long>>())).ReturnsAsync((int?)null);
        var viewModel = await AnalyzedAsync(Report(files: [Missing(20), Missing(21)]));
        viewModel.ConsistencyPills[3].SelectCommand.Execute(null);

        // Act
        await viewModel.FixAllCommand.ExecuteAsync(null);

        // Assert
        Assert.All(viewModel.CurrentConsistencyIssues, issue =>
        {
            Assert.False(issue.IsFixed);
            Assert.Equal(LibraryHealthTextKeys.FixFailed, issue.StatusText);
        });
    }

    [Fact(DisplayName = "merge_notice_shows_on_artist_names_only_when_tag_writing_is_off")]
    public async Task MergeNotice_ShowsOnlyWhenTagWritingIsOff()
    {
        // Arrange
        _actions.SetupGet(a => a.CanMerge).Returns(false);
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));

        // Act
        viewModel.Cards[4].SelectCommand.Execute(null);
        var onNames = viewModel.ShowMergeDisabled;
        viewModel.ArtistPills[1].SelectCommand.Execute(null);

        // Assert
        Assert.True(onNames);
        Assert.False(viewModel.ShowMergeDisabled);
        Assert.Equal(LibraryHealthTextKeys.MergeDisabled, viewModel.MergeDisabledText);
    }

    [Fact(DisplayName = "confirmed_tag_writing_enables_merge_and_runs_the_analysis_again")]
    public async Task EnableTagWriting_Confirmed_EnablesMergeAndReanalyzes()
    {
        // Arrange
        var canMerge = false;
        _actions.SetupGet(a => a.CanMerge).Returns(() => canMerge);
        _actions.Setup(a => a.ConfirmAsync(LibraryHealthTextKeys.EnableTagWritingTitle, LibraryHealthTextKeys.EnableTagWritingText, LibraryHealthTextKeys.EnableTagWritingConfirm, LibraryHealthTextKeys.CancelButton)).ReturnsAsync(true);
        _actions.Setup(a => a.EnableTagWritingAsync()).Callback(() => canMerge = true).Returns(Task.CompletedTask);
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));
        viewModel.Cards[4].SelectCommand.Execute(null);
        Assert.False(viewModel.ArtistNameGroups[0].MergeCommand.CanExecute(null));

        // Act
        await viewModel.EnableTagWritingCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.EnableTagWritingAsync(), Times.Once);
        Assert.Equal(2, _mediator.Sent<GetLibraryHealthRequest>().Count());
        Assert.False(viewModel.ShowMergeDisabled);
        Assert.True(viewModel.ArtistNameGroups[0].MergeCommand.CanExecute(null));
    }

    [Fact(DisplayName = "cancelled_tag_writing_changes_nothing")]
    public async Task EnableTagWriting_Cancelled_ChangesNothing()
    {
        // Arrange
        _actions.SetupGet(a => a.CanMerge).Returns(false);
        var viewModel = await AnalyzedAsync(Report(names: [NameGroup(EArtistNameMatch.Probable)]));

        // Act
        await viewModel.EnableTagWritingCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.EnableTagWritingAsync(), Times.Never);
        Assert.Single(_mediator.Sent<GetLibraryHealthRequest>());
    }

    [Fact(DisplayName = "issue_rows_open_their_album_playlist_or_track")]
    public async Task IssueRows_OpenTheirTarget()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(trackCounts: [Mismatch(3)], playlists: [Orphans(8)], files: [Missing(20)]));

        // Act
        viewModel.ConsistencyPills[1].SelectCommand.Execute(null);
        viewModel.CurrentConsistencyIssues[0].OpenCommand.Execute(null);
        viewModel.ConsistencyPills[2].SelectCommand.Execute(null);
        viewModel.CurrentConsistencyIssues[0].OpenCommand.Execute(null);
        viewModel.ConsistencyPills[3].SelectCommand.Execute(null);
        viewModel.CurrentConsistencyIssues[0].OpenCommand.Execute(null);

        // Assert
        _actions.Verify(a => a.OpenAlbum(3), Times.Once);
        _actions.Verify(a => a.OpenPlaylist(8), Times.Once);
        _actions.Verify(a => a.OpenTrack(20), Times.Once);
    }

    [Fact(DisplayName = "track_count_row_shows_both_counts")]
    public async Task TrackCountRow_ShowsBothCounts()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(trackCounts: [Mismatch(3)]));

        // Act
        viewModel.ConsistencyPills[1].SelectCommand.Execute(null);
        var row = viewModel.CurrentConsistencyIssues[0];

        // Assert
        Assert.Equal(LibraryHealthTextKeys.LabelStoredCount, row.FromLabel);
        Assert.Equal(LibraryHealthTextKeys.TrackCountMany, row.FromText);
        Assert.Equal(LibraryHealthTextKeys.LabelActualCount, row.ToLabel);
    }

    [Fact(DisplayName = "track_count_row_opens_the_album_folder")]
    public async Task TrackCountRow_OpensTheAlbumFolder()
    {
        // Arrange
        _actions.Setup(a => a.OpenAlbumFolderAsync(It.IsAny<string>())).ReturnsAsync(true);
        var viewModel = await AnalyzedAsync(Report(trackCounts: [Mismatch(3)]));
        viewModel.ConsistencyPills[1].SelectCommand.Execute(null);
        var row = viewModel.CurrentConsistencyIssues[0];

        // Act
        await row.OpenFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.True(row.HasFolder);
        _actions.Verify(a => a.OpenAlbumFolderAsync("D:\\Music\\Album 3"), Times.Once);
    }

    [Fact(DisplayName = "restored_state_brings_back_the_section_and_the_pills")]
    public async Task RestoreState_BringsBackTheSectionAndThePills()
    {
        // Arrange
        var source = await AnalyzedAsync(Report(trackCounts: [Mismatch(3)]));
        source.SelectedSection = ELibraryHealthSection.Consistency;
        source.ConsistencyFilter = EConsistencyFilter.TrackCounts;
        source.ArtistFilter = EArtistFilter.Photo;
        source.TagFilter = EIncompleteTagKind.MissingAlbumYear;
        var state = source.CaptureState();
        var restored = CreateViewModel();

        // Act
        restored.RestoreState(state);
        await restored.AnalyzeAsync();

        // Assert
        Assert.Equal(ELibraryHealthSection.Consistency, restored.SelectedSection);
        Assert.Equal(EConsistencyFilter.TrackCounts, restored.ConsistencyFilter);
        Assert.Equal(EArtistFilter.Photo, restored.ArtistFilter);
        Assert.Equal(EIncompleteTagKind.MissingAlbumYear, restored.TagFilter);
        Assert.True(restored.ShowConsistency);
        Assert.Equal(3, Assert.Single(restored.CurrentConsistencyIssues).Id);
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

    [Fact(DisplayName = "the_name_written_in_the_biography_comes_first_and_is_kept_by_the_merge")]
    public async Task NameGroup_NamedInBiography_ComesFirstAndIsKept()
    {
        // Arrange
        var group = NameGroup(EArtistNameMatch.Probable) with { BiographyNamedArtistId = 2 };
        var viewModel = await AnalyzedAsync(Report(names: [group]));

        // Act
        await viewModel.ArtistNameGroups[0].MergeCommand.ExecuteAsync(null);

        // Assert
        var names = viewModel.ArtistNameGroups[0].Names;
        Assert.Equal(2, names[0].ArtistId);
        Assert.True(names[0].IsNamedInBiography);
        Assert.False(names[1].IsNamedInBiography);
        _actions.Verify(a => a.MergeArtistsAsync(new ArtistMergeChoice(2, "The beatles"), new ArtistMergeChoice(1, "Beatles"), false), Times.Once);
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
            duplicates: [Group("A")],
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

    private static LowQualityAlbum QualityAlbum(EQualityIssueKind kind, long? albumId, int affected = 2, int total = 2, bool compilation = false)
    {
        LowQualityTrack[] tracks = [.. Enumerable.Range(1, affected).Select(i => new LowQualityTrack(i, $"Track {i}", $"D:\\Music\\{albumId}\\{i}.mp3", 96))];

        return new LowQualityAlbum(kind, albumId, albumId.HasValue ? $"Album {albumId}" : null, 3, "Artist", compilation, total, affected, 96, 96, tracks);
    }

    [Fact(DisplayName = "quality_card_shows_low_albums_and_hints_the_others")]
    public async Task QualityCard_ShowsLowAlbumsAndHintsTheOthers()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.CardQualityHint)).Returns("{0} medium · {1} suspect");
        var report = Report(quality:
        [
            QualityAlbum(EQualityIssueKind.Low, 1),
            QualityAlbum(EQualityIssueKind.Low, 2),
            QualityAlbum(EQualityIssueKind.Medium, 3),
            QualityAlbum(EQualityIssueKind.Medium, 4),
            QualityAlbum(EQualityIssueKind.Medium, 5),
            QualityAlbum(EQualityIssueKind.SuspectLossless, 6)
        ]);

        // Act
        var viewModel = await AnalyzedAsync(report);

        // Assert
        Assert.Equal(LibraryHealthTextKeys.CardQuality, viewModel.Cards[1].Label);
        Assert.Equal("2", viewModel.Cards[1].Count);
        Assert.Equal("3 medium · 1 suspect", viewModel.Cards[1].Hint);
        Assert.Equal(["2", "3", "1"], viewModel.QualityPills.Select(pill => pill.Count));
        Assert.Equal(LibraryHealthTextKeys.PillQualityLow, viewModel.QualityPills[0].Label);
    }

    [Fact(DisplayName = "quality_list_shows_every_kind_ordered_by_kind_by_default")]
    public async Task QualityList_ShowsEveryKindOrderedByKindByDefault()
    {
        // Arrange
        var report = Report(quality:
        [
            QualityAlbum(EQualityIssueKind.SuspectLossless, 1),
            QualityAlbum(EQualityIssueKind.Low, 2),
            QualityAlbum(EQualityIssueKind.Medium, 3),
            QualityAlbum(EQualityIssueKind.Low, 1)
        ]);

        // Act
        var viewModel = await AnalyzedAsync(report);
        viewModel.Cards[1].SelectCommand.Execute(null);

        // Assert
        Assert.True(viewModel.ShowQuality);
        Assert.Null(viewModel.QualityFilter);
        Assert.Equal(
            [(EQualityIssueKind.Low, 2L), (EQualityIssueKind.Low, 1L), (EQualityIssueKind.Medium, 3L), (EQualityIssueKind.SuspectLossless, 1L)],
            viewModel.CurrentLowQualityAlbums.Select(album => (album.Kind, album.AlbumId!.Value)));
        Assert.Equal(
            [LibraryHealthTextKeys.QualityBadgeLow, LibraryHealthTextKeys.QualityBadgeLow, LibraryHealthTextKeys.QualityBadgeMedium, LibraryHealthTextKeys.QualityBadgeSuspect],
            viewModel.CurrentLowQualityAlbums.Select(album => album.KindText));
        Assert.Equal(LibraryHealthTextKeys.HelpQualityAll, viewModel.HelpText);
        Assert.All(viewModel.QualityPills, pill => Assert.False(pill.IsSelected));
    }

    [Fact(DisplayName = "quality_pill_keeps_its_kind_only")]
    public async Task QualityPill_KeepsItsKindOnly()
    {
        // Arrange
        var report = Report(quality:
        [
            QualityAlbum(EQualityIssueKind.Low, 1),
            QualityAlbum(EQualityIssueKind.Medium, 2),
            QualityAlbum(EQualityIssueKind.SuspectLossless, 3)
        ]);
        var viewModel = await AnalyzedAsync(report);
        viewModel.Cards[1].SelectCommand.Execute(null);

        // Act
        viewModel.QualityPills[2].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(EQualityIssueKind.SuspectLossless, viewModel.QualityFilter);
        Assert.Equal(3, Assert.Single(viewModel.CurrentLowQualityAlbums).AlbumId);
        Assert.Equal(LibraryHealthTextKeys.HelpQualitySuspect, viewModel.HelpText);
        Assert.True(viewModel.QualityPills[2].IsSelected);
        Assert.False(viewModel.QualityPills[0].IsSelected);
    }

    [Fact(DisplayName = "second_click_on_the_quality_pill_lists_every_kind_again")]
    public async Task SecondClickOnTheQualityPill_ListsEveryKindAgain()
    {
        // Arrange
        var report = Report(quality:
        [
            QualityAlbum(EQualityIssueKind.Low, 1),
            QualityAlbum(EQualityIssueKind.Medium, 2),
            QualityAlbum(EQualityIssueKind.SuspectLossless, 3)
        ]);
        var viewModel = await AnalyzedAsync(report);
        viewModel.QualityPills[1].SelectCommand.Execute(null);

        // Act
        viewModel.QualityPills[1].SelectCommand.Execute(null);

        // Assert
        Assert.Null(viewModel.QualityFilter);
        Assert.Equal([1L, 2L, 3L], viewModel.CurrentLowQualityAlbums.Select(album => album.AlbumId!.Value));
        Assert.All(viewModel.QualityPills, pill => Assert.False(pill.IsSelected));
    }

    [Fact(DisplayName = "another_quality_pill_switches_the_kind_kept")]
    public async Task AnotherQualityPill_SwitchesTheKindKept()
    {
        // Arrange
        var report = Report(quality: [QualityAlbum(EQualityIssueKind.Low, 1), QualityAlbum(EQualityIssueKind.Medium, 2)]);
        var viewModel = await AnalyzedAsync(report);
        viewModel.QualityPills[0].SelectCommand.Execute(null);

        // Act
        viewModel.QualityPills[1].SelectCommand.Execute(null);

        // Assert
        Assert.Equal(EQualityIssueKind.Medium, viewModel.QualityFilter);
        Assert.Equal(2, Assert.Single(viewModel.CurrentLowQualityAlbums).AlbumId);
    }

    [Fact(DisplayName = "search_spans_every_quality_kind_when_no_pill_is_chosen")]
    public async Task Search_SpansEveryQualityKindWhenNoPillIsChosen()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.SearchCount)).Returns("{0} of {1}");
        var report = Report(quality:
        [
            new LowQualityAlbum(EQualityIssueKind.Low, 1, "Lemonade", 7, "Beyoncé", false, 12, 12, 96, 96, []),
            new LowQualityAlbum(EQualityIssueKind.SuspectLossless, 2, "Renaissance", 7, "Beyoncé", false, 16, 16, 150, 150, []),
            QualityAlbum(EQualityIssueKind.Medium, 3)
        ]);
        var viewModel = await AnalyzedAsync(report);
        viewModel.SelectedSection = ELibraryHealthSection.Quality;

        // Act
        viewModel.SearchText = "beyonce";

        // Assert
        Assert.Equal([1L, 2L], viewModel.CurrentLowQualityAlbums.Select(album => album.AlbumId!.Value));
        Assert.Equal("2 of 3", viewModel.SearchCountText);
    }

    [Fact(DisplayName = "empty_quality_list_shows_the_empty_state_of_every_kind")]
    public async Task EmptyQualityList_ShowsTheEmptyStateOfEveryKind()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report());

        // Act
        viewModel.SelectedSection = ELibraryHealthSection.Quality;

        // Assert
        Assert.True(viewModel.IsEmpty);
        Assert.Equal(LibraryHealthTextKeys.EmptyQualityAll, viewModel.EmptyText);
    }

    [Fact(DisplayName = "empty_quality_pill_shows_its_empty_state")]
    public async Task EmptyQualityPill_ShowsItsEmptyState()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(quality: [QualityAlbum(EQualityIssueKind.Low, 1)]));
        viewModel.SelectedSection = ELibraryHealthSection.Quality;

        // Act
        viewModel.QualityFilter = EQualityIssueKind.Medium;

        // Assert
        Assert.True(viewModel.IsEmpty);
        Assert.Equal(LibraryHealthTextKeys.EmptyQualityMedium, viewModel.EmptyText);
        Assert.Equal(LibraryHealthTextKeys.HelpQualityMedium, viewModel.HelpText);
    }

    [Fact(DisplayName = "a_compilation_shows_the_compilation_text_in_place_of_the_artist")]
    public async Task QualityCompilation_ShowsTheCompilationText()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.QualitySubtitle)).Returns("{0}|{1}/{2}|{3}");
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.Compilation)).Returns("Compilation");
        var report = Report(quality: [QualityAlbum(EQualityIssueKind.Low, 1, compilation: true), QualityAlbum(EQualityIssueKind.Low, 2)]);

        // Act
        var viewModel = await AnalyzedAsync(report);

        // Assert
        Assert.Equal("Compilation|2/2|96", viewModel.CurrentLowQualityAlbums.Single(album => album.AlbumId == 1).Subtitle);
        Assert.Equal("Artist|2/2|96", viewModel.CurrentLowQualityAlbums.Single(album => album.AlbumId == 2).Subtitle);
    }

    [Fact(DisplayName = "quality_album_buttons_open_the_album_and_reveal_the_first_file")]
    public async Task QualityAlbum_ButtonsOpenTheAlbumAndRevealTheFirstFile()
    {
        // Arrange
        _actions.Setup(a => a.RevealFileAsync(It.IsAny<string>())).ReturnsAsync(true);
        var viewModel = await AnalyzedAsync(Report(quality: [QualityAlbum(EQualityIssueKind.Low, 7)]));
        var album = Assert.Single(viewModel.CurrentLowQualityAlbums);

        // Act
        album.OpenAlbumCommand.Execute(null);
        await album.OpenFolderCommand.ExecuteAsync(null);

        // Assert
        _actions.Verify(a => a.OpenAlbum(7), Times.Once);
        _actions.Verify(a => a.RevealFileAsync("D:\\Music\\7\\1.mp3"), Times.Once);
    }

    [Fact(DisplayName = "tracks_without_album_open_the_artist")]
    public async Task QualityRowWithoutAlbum_OpensTheArtist()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report(quality: [QualityAlbum(EQualityIssueKind.Low, null)]));
        var album = Assert.Single(viewModel.CurrentLowQualityAlbums);

        // Act
        album.OpenAlbumCommand.Execute(null);

        // Assert
        Assert.Equal(LibraryHealthTextKeys.NoAlbum, album.Title);
        _actions.Verify(a => a.OpenArtist(3), Times.Once);
        _actions.Verify(a => a.OpenAlbum(It.IsAny<long>()), Times.Never);
    }

    [Fact(DisplayName = "restored_state_brings_back_the_list_of_every_quality_kind")]
    public async Task RestoreState_BringsBackTheListOfEveryQualityKind()
    {
        // Arrange
        var report = Report(quality: [QualityAlbum(EQualityIssueKind.Low, 1), QualityAlbum(EQualityIssueKind.Medium, 2)]);
        var source = await AnalyzedAsync(report);
        var restored = await AnalyzedAsync(report);
        restored.QualityPills[1].SelectCommand.Execute(null);
        var state = source.CaptureState();

        // Act
        restored.RestoreState(state);

        // Assert
        Assert.Null(state.QualityFilter);
        Assert.Null(restored.QualityFilter);
        Assert.Equal(2, restored.CurrentLowQualityAlbums.Count);
    }

    [Fact(DisplayName = "restored_state_brings_back_the_quality_pill")]
    public async Task RestoreState_BringsBackTheQualityPill()
    {
        // Arrange
        var report = Report(quality: [QualityAlbum(EQualityIssueKind.Low, 1), QualityAlbum(EQualityIssueKind.Medium, 2)]);
        var source = await AnalyzedAsync(report);
        source.SelectedSection = ELibraryHealthSection.Quality;
        source.QualityFilter = EQualityIssueKind.Medium;
        var state = source.CaptureState();
        var restored = CreateViewModel();

        // Act
        restored.RestoreState(state);
        await restored.AnalyzeAsync();

        // Assert
        Assert.Equal(EQualityIssueKind.Medium, state.QualityFilter);
        Assert.Equal(ELibraryHealthSection.Quality, restored.SelectedSection);
        Assert.Equal(EQualityIssueKind.Medium, restored.QualityFilter);
        Assert.True(restored.ShowQuality);
        Assert.Equal(2, Assert.Single(restored.CurrentLowQualityAlbums).AlbumId);
    }

    private static LibraryHealthReport SearchReport()
    {
        return Report(
            duplicates: [new DuplicateGroup("Halo", 7, "Beyoncé", [DuplicateFile(1, 10, true), DuplicateFile(2, 10, false)]), Group("Yesterday")],
            covers: [new MissingCoverAlbum(1, "Lemonade", "C:\\Music\\Lemonade", 7, "Beyoncé"), new MissingCoverAlbum(2, "Abbey Road", "C:\\Music\\Abbey Road", 3, "The Beatles")],
            tags: [new IncompleteTagItem(EIncompleteTagKind.MissingTrackNumber, false, 1, "Formation", 1, "Lemonade", "Beyoncé", "C:\\Music\\1.mp3"), TrackTag(EIncompleteTagKind.MissingTrackNumber, 2)],
            photos: [new ArtistWithoutPhoto(7, "Beyoncé", 6), new ArtistWithoutPhoto(3, "The Beatles", 12)],
            names: [NameGroup(EArtistNameMatch.Probable)],
            trackCounts: [new AlbumTrackCountMismatch(1, "Lemonade", "Beyoncé", "D:\\Music\\Lemonade", 12, 13), Mismatch(2)],
            quality: [new LowQualityAlbum(EQualityIssueKind.Low, 1, "Lemonade", 7, "Beyoncé", false, 12, 12, 96, 128, []), QualityAlbum(EQualityIssueKind.Low, 2)]);
    }

    [Fact(DisplayName = "search_filters_every_list_ignoring_case_and_accents")]
    public async Task Search_FiltersEveryListIgnoringCaseAndAccents()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(SearchReport());

        // Act
        viewModel.SearchText = "  BEYONCE ";

        // Assert
        Assert.Equal("Halo", Assert.Single(viewModel.CurrentDuplicates).Title);
        Assert.Equal("Lemonade", Assert.Single(viewModel.MissingCovers).Name);
        Assert.Equal("Formation", Assert.Single(viewModel.CurrentIncompleteTags).Title);
        Assert.Equal("Beyoncé", Assert.Single(viewModel.ArtistsWithoutPhoto).Name);
        Assert.Empty(viewModel.ArtistNameGroups);
        Assert.Equal(1, Assert.Single(viewModel.CurrentLowQualityAlbums).AlbumId);
    }

    [Fact(DisplayName = "search_filters_the_rows_of_the_chosen_pill_only")]
    public async Task Search_FiltersTheRowsOfTheChosenPillOnly()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(SearchReport());
        viewModel.SelectedSection = ELibraryHealthSection.Consistency;
        viewModel.ConsistencyFilter = EConsistencyFilter.TrackCounts;

        // Act
        viewModel.SearchText = "lemon";

        // Assert
        Assert.Equal(1, Assert.Single(viewModel.CurrentConsistencyIssues).Id);
    }

    [Fact(DisplayName = "search_finds_a_duplicate_group_by_the_path_of_its_files")]
    public async Task Search_FindsADuplicateGroupByThePathOfItsFiles()
    {
        // Arrange
        DuplicateFile rip = new(5, "D:\\Rips\\halo.flac", 10, "Album", "FLAC", true, 900, 30_000_000, 0, 0, true);
        var viewModel = await AnalyzedAsync(Report(duplicates: [new DuplicateGroup("Halo", 7, "Beyoncé", [rip]), Group("Yesterday")]));

        // Act
        viewModel.SearchText = "rips";

        // Assert
        Assert.Equal("Halo", Assert.Single(viewModel.CurrentDuplicates).Title);
    }

    [Fact(DisplayName = "search_keeps_the_counts_of_the_cards_and_the_pills")]
    public async Task Search_KeepsTheCountsOfTheCardsAndThePills()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(SearchReport());
        string[] cards = [.. viewModel.Cards.Select(card => card.Count)];
        string[] pills = [.. viewModel.ArtistPills.Select(pill => pill.Count)];

        // Act
        viewModel.SearchText = "beyonce";

        // Assert
        Assert.Equal(cards, viewModel.Cards.Select(card => card.Count));
        Assert.Equal(pills, viewModel.ArtistPills.Select(pill => pill.Count));
        Assert.Equal(["2", "2", "2", "2", "3", "2"], cards);
    }

    [Fact(DisplayName = "search_without_result_names_the_search_text_in_the_empty_state")]
    public async Task Search_WithoutResultNamesTheSearchTextInTheEmptyState()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.EmptySearch)).Returns("No result for {0}");
        var viewModel = await AnalyzedAsync(SearchReport());

        // Act
        viewModel.SearchText = " nirvana ";

        // Assert
        Assert.True(viewModel.IsEmpty);
        Assert.Equal("No result for nirvana", viewModel.EmptyText);
        Assert.Equal(LibraryHealthTextKeys.EmptySearchTitle, viewModel.EmptyTitle);
        Assert.Equal("", viewModel.EmptyGlyph);
    }

    [Fact(DisplayName = "empty_state_without_search_keeps_the_nothing_to_report_title_and_check_mark")]
    public async Task EmptyState_WithoutSearch_KeepsTheNothingToReportTitle()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(Report());

        // Act
        viewModel.SearchText = string.Empty;

        // Assert
        Assert.True(viewModel.IsEmpty);
        Assert.Equal(LibraryHealthTextKeys.EmptyTitle, viewModel.EmptyTitle);
        Assert.Equal("", viewModel.EmptyGlyph);
    }

    [Fact(DisplayName = "search_count_shows_the_rows_kept_out_of_the_rows_of_the_pill")]
    public async Task SearchCount_ShowsTheRowsKeptOutOfTheRowsOfThePill()
    {
        // Arrange
        _resources.Setup(r => r.GetString(LibraryHealthTextKeys.SearchCount)).Returns("{0} of {1}");
        var viewModel = await AnalyzedAsync(SearchReport());
        viewModel.SelectedSection = ELibraryHealthSection.Consistency;
        viewModel.ConsistencyFilter = EConsistencyFilter.TrackCounts;
        Assert.False(viewModel.ShowSearchCount);

        // Act
        viewModel.SearchText = "lemon";

        // Assert
        Assert.True(viewModel.ShowSearchCount);
        Assert.Equal("1 of 2", viewModel.SearchCountText);
    }

    [Fact(DisplayName = "clearing_the_search_brings_back_every_row")]
    public async Task ClearingTheSearch_BringsBackEveryRow()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(SearchReport());
        viewModel.SearchText = "beyonce";

        // Act
        viewModel.SearchText = "   ";

        // Assert
        Assert.Equal(2, viewModel.CurrentDuplicates.Count);
        Assert.Equal(2, viewModel.MissingCovers.Count);
        Assert.Equal(2, viewModel.ArtistsWithoutPhoto.Count);
        Assert.Single(viewModel.ArtistNameGroups);
        Assert.Equal(LibraryHealthTextKeys.EmptyDuplicates, viewModel.EmptyText);
    }

    [Fact(DisplayName = "search_finds_a_close_names_group_by_any_of_its_names")]
    public async Task Search_FindsACloseNamesGroupByAnyOfItsNames()
    {
        // Arrange
        var viewModel = await AnalyzedAsync(SearchReport());

        // Act
        viewModel.SearchText = "the beat";

        // Assert
        Assert.Single(viewModel.ArtistNameGroups);
        Assert.Equal("The Beatles", Assert.Single(viewModel.ArtistsWithoutPhoto).Name);
    }

    [Fact(DisplayName = "restored_state_brings_back_the_search_and_filters_the_new_analysis")]
    public async Task RestoreState_BringsBackTheSearchAndFiltersTheNewAnalysis()
    {
        // Arrange
        var source = await AnalyzedAsync(SearchReport());
        source.SearchText = "beyonce";
        var state = source.CaptureState();
        var restored = CreateViewModel();

        // Act
        restored.RestoreState(state);
        await restored.AnalyzeAsync();

        // Assert
        Assert.Equal("beyonce", restored.SearchText);
        Assert.Equal("Halo", Assert.Single(restored.CurrentDuplicates).Title);
        Assert.Equal("Lemonade", Assert.Single(restored.MissingCovers).Name);
    }
}