using Moq;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;
using static Rok.PresentationTests.ViewModels.LibraryHealth.ReplaceAlbumTestData;

namespace Rok.PresentationTests.ViewModels.LibraryHealth;

public class ReplaceAlbumDialogViewModelTests
{
    private readonly Mock<ILibraryHealthActions> _actions = new();
    private readonly Mock<IStringResourceProvider> _resources = new();

    public ReplaceAlbumDialogViewModelTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
    }

    private ReplaceAlbumDialogViewModel CreateViewModel()
    {
        return new ReplaceAlbumDialogViewModel(_actions.Object, new ReplaceAlbumTexts(new LibraryHealthTexts(_resources.Object)));
    }

    private void SetupPreview(LibraryAlbum album, IReadOnlyList<RipFile> rips, bool suggestWhole = false)
    {
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), It.IsAny<bool>()))
            .ReturnsAsync((long _, string _, IReadOnlyDictionary<long, string?> forced, RipFolderContent? _, bool whole) =>
                new AlbumReplacementPreviewResult(Preview(album, rips, forced, whole, suggestWhole), null, null));
    }

    [Fact(DisplayName = "rows_show_replaced_added_and_unchanged_states_with_the_cleaned_title")]
    public async Task LoadAsync_ShowsEachRowState()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Song Two", 2), TrackOf(3, "Zeta", 9, 300)]);
        SetupPreview(album, [RipOf("Intro", 1, 100), RipOf("Song Two (Live)", 2), RipOf("Bonus", 3, 150)]);
        var viewModel = CreateViewModel();

        var loaded = await viewModel.LoadAsync(10, RipFolder);

        Assert.True(loaded);
        Assert.Equal(3, viewModel.Rows.Count(pair => pair.Current is not null));
        Assert.Collection(
            viewModel.Rows,
            pair => Assert.Equal((ERowState.Replaced, "Intro", "Intro"), (pair.After.State, pair.After.Title, pair.CurrentTitle)),
            pair => Assert.Equal((ERowState.Replaced, "Song Two", "Song Two"), (pair.After.State, pair.After.Title, pair.CurrentTitle)),
            pair => Assert.Equal((ERowState.Added, "Bonus", "—"), (pair.After.State, pair.After.Title, pair.CurrentTitle)),
            pair => Assert.Equal((ERowState.Unchanged, "Zeta", "Zeta"), (pair.After.State, pair.After.Title, pair.CurrentTitle)));
        Assert.Null(viewModel.Rows.Single(pair => pair.After.State == ERowState.Added).Current);
        Assert.True(viewModel.CanImport);
    }

    [Fact(DisplayName = "header_shows_the_album_folder_and_opens_both_folders")]
    public async Task OpenFolderCommands_OpenTheRipAndTheAlbumFolders()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1)]);
        SetupPreview(album, [RipOf("Intro", 1)]);
        _actions.Setup(a => a.OpenAlbumFolderAsync(It.IsAny<string>())).ReturnsAsync(true);
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);

        // Act
        await viewModel.OpenRipFolderCommand.ExecuteAsync(null);
        await viewModel.OpenAlbumFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal((LibraryFolder, true), (viewModel.AlbumFolder, viewModel.HasAlbumFolder));
        _actions.Verify(a => a.OpenAlbumFolderAsync(RipFolder), Times.Once);
        _actions.Verify(a => a.OpenAlbumFolderAsync(LibraryFolder), Times.Once);
    }

    [Fact(DisplayName = "matching_rip_shows_only_green_checks")]
    public async Task LoadAsync_MatchingRip_ShowsOnlyGreenChecks()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Song Two", 2)]);
        SetupPreview(album, [RipOf("Intro", 1, 100), RipOf("song two (Live)", 2)]);
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.Equal(["replaceAlbumCheckCountSame", "replaceAlbumCheckTitlesSame"], viewModel.Checks.Select(check => check.Text));
        Assert.All(viewModel.Checks, check => Assert.True(check.IsOk));
        Assert.All(viewModel.Rows, pair => Assert.True(pair.After.IsOk && !pair.After.IsWarning));
    }

    [Fact(DisplayName = "checks_warn_about_another_count_a_changed_title_and_a_track_without_file")]
    public async Task LoadAsync_Differences_AreWarned()
    {
        // Arrange
        _resources.Setup(r => r.GetString("replaceAlbumCheckCountDiffers")).Returns("{0} album, {1} rip");
        _resources.Setup(r => r.GetString("replaceAlbumCheckTitlesDiffer")).Returns("titles {0}");
        _resources.Setup(r => r.GetString("replaceAlbumCheckWithoutFile")).Returns("without file {0}");
        _resources.Setup(r => r.GetString("replaceAlbumTitleChanged")).Returns("was {0}");
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Song Two", 2), TrackOf(3, "Zeta", 9, 300)]);
        SetupPreview(album, [RipOf("Intro", 1, 100), RipOf("Song Two Part 1", 2)]);
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.Equal(["3 album, 2 rip", "titles 1", "without file 1"], viewModel.Checks.Select(check => check.Text));
        Assert.All(viewModel.Checks, check => Assert.True(check.IsWarning));
        var changed = viewModel.Rows.Single(pair => pair.After.TitleDiffers).After;
        Assert.Equal(("Song Two Part 1", "was Song Two"), (changed.Title, changed.TitleDiffersText));
        Assert.True(changed.IsWarning);
        Assert.False(changed.IsOk);
    }

    [Fact(DisplayName = "blockers_turn_the_import_button_off")]
    public async Task LoadAsync_WithBlocker_CannotImport()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1)], pendingTagWrites: true);
        SetupPreview(album, [RipOf("Intro", 1)]);
        var viewModel = CreateViewModel();

        await viewModel.LoadAsync(10, RipFolder);

        Assert.True(viewModel.HasBlockers);
        Assert.Equal(["replaceAlbumBlockerPendingTagWrites"], viewModel.Blockers);
        Assert.False(viewModel.CanImport);
    }

    [Fact(DisplayName = "a_refused_first_preview_gives_a_load_error")]
    public async Task LoadAsync_Refused_SetsLoadError()
    {
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), null, It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementPreviewResult(null, "album.replace.busy", null));
        var viewModel = CreateViewModel();

        var loaded = await viewModel.LoadAsync(10, RipFolder);

        Assert.False(loaded);
        Assert.Equal("replaceAlbumErrorBusy", viewModel.LoadError);
        Assert.False(viewModel.CanImport);
    }

    [Fact(DisplayName = "lower_bitrate_rip_is_a_row_to_check_with_the_rip_checked_and_a_keep_choice")]
    public async Task LoadAsync_LowerQualityRip_IsRowToReviewWithTheRipChecked()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100, 320_000)]);
        var rip = RipOf("Intro", 1, 100, 64_000);
        SetupPreview(album, [rip]);
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        var row = Assert.Single(viewModel.Rows).After;
        Assert.Equal(ERowState.ToReview, row.State);
        Assert.Equal("replaceAlbumReasonLowerQuality", row.Reason);
        Assert.Equal(2, row.Options.Count);
        Assert.Equal(rip.Path, row.SelectedChoice!.Path);
        Assert.Equal([true, false], row.Options.Select(option => option.IsSelected));
        Assert.Equal("Intro · replaceAlbumBitrate · 1:40", row.Options[0].Label);
        Assert.Equal(row.Options[0].GroupName, row.Options[1].GroupName);
        Assert.True(viewModel.CanImport);
    }

    [Fact(DisplayName = "checking_the_keep_radio_button_keeps_the_current_track_and_unchecks_the_rip")]
    public async Task Options_CheckingKeep_KeepsTheCurrentTrack()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100, 320_000)]);
        SetupPreview(album, [RipOf("Intro", 1, 100, 64_000)]);
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);
        var row = Assert.Single(viewModel.Rows).After;
        var keep = row.Options[1];
        var ripChanged = new List<string?>();
        row.Options[0].PropertyChanged += (_, e) => ripChanged.Add(e.PropertyName);

        // Act
        keep.IsSelected = true;
        await Task.Yield();

        // Assert
        Assert.False(row.Options[0].IsSelected);
        Assert.Contains(nameof(ReplaceChoiceOption.IsSelected), ripChanged);
        _actions.Verify(
            a => a.PreviewReplacementAsync(10, RipFolder, It.Is<IReadOnlyDictionary<long, string?>>(forced => forced.Count == 1 && forced[1] == null), It.IsAny<RipFolderContent?>(), It.IsAny<bool>()),
            Times.Once);
        var updated = Assert.Single(viewModel.Rows).After;
        Assert.Null(updated.SelectedChoice!.Path);
    }

    [Fact(DisplayName = "the_list_of_choices_is_named_after_the_track_for_screen_readers")]
    public async Task LoadAsync_ChoiceList_IsNamedAfterTheTrack()
    {
        // Arrange
        _resources.Setup(r => r.GetString("replaceAlbumChoiceLabel")).Returns("Rip file for {0}");
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100, 320_000), TrackOf(2, "Outro", 2, 100, 320_000)]);
        SetupPreview(album, [RipOf("Intro", 1, 100, 64_000), RipOf("Outro", 2, 100, 320_000)]);
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.Equal("Rip file for Intro", viewModel.Rows.Single(pair => pair.After.HasChoices).After.ChoiceLabel);
        Assert.All(viewModel.Rows.Where(pair => !pair.After.HasChoices), pair => Assert.Empty(pair.After.ChoiceLabel));
    }

    [Fact(DisplayName = "the_rip_is_chosen_at_load_with_the_cached_rips_and_the_forced_pairing")]
    public async Task LoadAsync_RowToReview_PreviewsAgainWithCacheAndForcedPairing()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100, 320_000)]);
        var rip = RipOf("Intro", 1, 100, 64_000);
        SetupPreview(album, [rip]);
        var viewModel = CreateViewModel();

        await viewModel.LoadAsync(10, RipFolder);

        _actions.Verify(
            a => a.PreviewReplacementAsync(
                10,
                RipFolder,
                It.Is<IReadOnlyDictionary<long, string?>>(forced => forced.Count == 1 && forced[1] == rip.Path),
                It.Is<RipFolderContent?>(cache => cache != null && cache.Rips.Count == 1),
                It.IsAny<bool>()),
            Times.Once);
        _actions.Verify(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), null, It.IsAny<bool>()), Times.Once);
        var updated = Assert.Single(viewModel.Rows).After;
        Assert.Equal(ERowState.ToReview, updated.State);
        Assert.Equal(rip.Path, updated.SelectedChoice!.Path);
        Assert.True(viewModel.CanImport);
    }

    [Fact(DisplayName = "import_gives_the_confirmed_plan_key_and_the_chosen_name")]
    public async Task ImportAsync_PassesPlanKeyForcedPairingsAndName()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        var rips = new[] { RipOf("Intro", 1, 100, album: "Album Remaster") };
        SetupPreview(album, rips);
        _actions
            .Setup(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementApplyResult(new AlbumReplacementOutcome(true, ["warning"]), null, null));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);
        viewModel.KeepCurrentName = true;

        var imported = await viewModel.ImportAsync();

        Assert.True(imported);
        Assert.True(viewModel.HasNameChoice);
        Assert.Equal(["warning"], viewModel.Outcome!.Warnings);
        _actions.Verify(
            a => a.ReplaceAlbumAsync(10, RipFolder, It.Is<IReadOnlyDictionary<long, string?>>(forced => forced.Count == 0), "Album", false, Preview(album, rips).PlanKey, It.IsAny<bool>()),
            Times.Once);
    }

    [Fact(DisplayName = "a_rip_that_differs_a_lot_checks_the_whole_album_box_and_shows_the_removed_tracks")]
    public async Task LoadAsync_WholeSuggested_ChecksTheBoxAndShowsRemovedRows()
    {
        // Arrange
        _resources.Setup(r => r.GetString("replaceAlbumCheckRemoved")).Returns("removed {0}");
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Extra", 2, 300)]);
        SetupPreview(album, [RipOf("Intro", 1, 100)], suggestWhole: true);
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.True(viewModel.ReplaceWholeAlbum);
        var removed = viewModel.Rows.Single(pair => pair.CurrentTitle == "Extra").After;
        Assert.Equal((ERowState.Removed, "replaceAlbumStateRemoved"), (removed.State, removed.StateText));
        Assert.Equal(("—", "—", string.Empty, string.Empty), (removed.Number, removed.Title, removed.FileName, removed.Quality));
        Assert.Same(removed, viewModel.Rows[^1].After);
        Assert.Contains("removed 1", viewModel.Checks.Select(check => check.Text));
        _actions.Verify(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), true), Times.Once);
    }

    [Fact(DisplayName = "a_rip_close_to_the_album_leaves_the_whole_album_box_unchecked")]
    public async Task LoadAsync_WholeNotSuggested_LeavesTheBoxUnchecked()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        SetupPreview(album, [RipOf("Intro", 1, 100)]);
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.False(viewModel.ReplaceWholeAlbum);
        _actions.Verify(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), true), Times.Never);
    }

    [Fact(DisplayName = "unchecking_the_whole_album_box_previews_again_and_keeps_the_extra_tracks")]
    public async Task ReplaceWholeAlbum_Unchecked_PreviewsAgainInPairedMode()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Extra", 2, 300)]);
        SetupPreview(album, [RipOf("Intro", 1, 100)], suggestWhole: true);
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);

        // Act
        viewModel.ReplaceWholeAlbum = false;

        // Assert
        Assert.False(viewModel.ReplaceWholeAlbum);
        Assert.Equal(ERowState.Unchanged, viewModel.Rows.Single(pair => pair.CurrentTitle == "Extra").After.State);
        Assert.True(viewModel.CanImport);
        _actions.Verify(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), false), Times.Exactly(2));
    }

    [Fact(DisplayName = "a_refused_whole_album_preview_unchecks_the_box_and_keeps_the_previous_rows")]
    public async Task ReplaceWholeAlbum_RefusedPreview_RevertsTheBox()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Extra", 2, 300)]);
        SetupPreview(album, [RipOf("Intro", 1, 100)]);
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), true))
            .ReturnsAsync(new AlbumReplacementPreviewResult(null, "album.replace.busy", "busy"));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);

        // Act
        viewModel.ReplaceWholeAlbum = true;

        // Assert
        Assert.False(viewModel.ReplaceWholeAlbum);
        Assert.True(viewModel.HasError);
        Assert.Equal(ERowState.Unchanged, viewModel.Rows.Single(pair => pair.CurrentTitle == "Extra").After.State);
        Assert.False(viewModel.IsBusy);
    }

    [Fact(DisplayName = "import_sends_the_whole_album_mode_the_user_saw")]
    public async Task ImportAsync_WholeAlbum_SendsTheMode()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100), TrackOf(2, "Extra", 2, 300)]);
        var rips = new[] { RipOf("Intro", 1, 100) };
        SetupPreview(album, rips, suggestWhole: true);
        _actions
            .Setup(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementApplyResult(new AlbumReplacementOutcome(true, []), null, null));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);

        // Act
        var imported = await viewModel.ImportAsync();

        // Assert
        Assert.True(imported);
        _actions.Verify(
            a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), It.IsAny<bool>(), Preview(album, rips, null, true).PlanKey, true),
            Times.Once);
    }

    private void SetupPreviewWithCover(LibraryAlbum album, IReadOnlyList<RipFile> rips, CoverChoice cover)
    {
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), It.IsAny<bool>()))
            .ReturnsAsync((long _, string _, IReadOnlyDictionary<long, string?> forced, RipFolderContent? _, bool whole) =>
                new AlbumReplacementPreviewResult(Preview(album, rips, forced, whole) with { Cover = cover }, null, null));
    }

    [Theory(DisplayName = "cover_choice_is_checked_at_first_whatever_the_cover_sizes")]
    [InlineData(1_048_576, "1200×1200, 512 KB|2000×2000, libraryHealthSizeMb")]
    [InlineData(262_144, "1200×1200, 512 KB|2000×2000, 256 KB")]
    [InlineData(47_315, "1200×1200, 512 KB|2000×2000, 46 KB")]
    [InlineData(0, "1200×1200, 512 KB|replaceAlbumCoverNone")]
    public async Task LoadAsync_RipCover_ChecksTheCopy(long currentBytes, string expectedText)
    {
        // Arrange
        _resources.Setup(r => r.GetString("replaceAlbumCoverSizes")).Returns("{0}|{1}");
        _resources.Setup(r => r.GetString("replaceAlbumSizeKb")).Returns("{0} KB");
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        var current = currentBytes == 0 ? null : new AlbumCover("cover.jpg", 2000, 2000, currentBytes);
        SetupPreviewWithCover(album, [RipOf("Intro", 1, 100)], new CoverChoice(new AlbumCover("rip.jpg", 1200, 1200, 524_288), current));
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.True(viewModel.HasCoverChoice);
        Assert.True(viewModel.CopyCover);
        Assert.Equal(expectedText, viewModel.CoverText);
    }

    [Fact(DisplayName = "import_copies_the_rip_cover_when_the_user_checks_it")]
    public async Task ImportAsync_CoverChecked_AsksToCopyTheCover()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        SetupPreviewWithCover(album, [RipOf("Intro", 1, 100)], new CoverChoice(new AlbumCover("rip.jpg", 600, 600, 900_000), new AlbumCover("cover.jpg", 2000, 2000, 300_000)));
        _actions
            .Setup(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementApplyResult(new AlbumReplacementOutcome(true, []), null, null));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);
        viewModel.CopyCover = true;

        // Act
        await viewModel.ImportAsync();

        // Assert
        _actions.Verify(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), true, It.IsAny<string>(), It.IsAny<bool>()), Times.Once);
    }

    [Fact(DisplayName = "rip_without_cover_offers_no_cover_choice_and_copies_nothing")]
    public async Task ImportAsync_NoRipCover_CopiesNothing()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        SetupPreview(album, [RipOf("Intro", 1, 100)]);
        _actions
            .Setup(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementApplyResult(new AlbumReplacementOutcome(true, []), null, null));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);
        viewModel.CopyCover = true;

        // Act
        await viewModel.ImportAsync();

        // Assert
        Assert.False(viewModel.HasCoverChoice);
        _actions.Verify(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), false, It.IsAny<string>(), It.IsAny<bool>()), Times.Once);
    }

    [Fact(DisplayName = "import_takes_the_rip_name_when_the_user_does_not_keep_the_current_one")]
    public async Task ImportAsync_WithoutKeepName_PassesNoName()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        SetupPreview(album, [RipOf("Intro", 1, 100)]);
        _actions
            .Setup(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementApplyResult(null, "album.replace.plan_changed", null));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);

        var imported = await viewModel.ImportAsync();

        Assert.False(imported);
        Assert.Equal("replaceAlbumErrorPlanChanged", viewModel.ErrorText);
        Assert.Null(viewModel.Outcome);
        _actions.Verify(a => a.ReplaceAlbumAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), null, It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Once);
    }

    [Fact(DisplayName = "keeping_the_current_name_lifts_the_name_taken_blocker_of_the_rip_name")]
    public async Task KeepCurrentName_RipNameTaken_LiftsTheNameBlocker()
    {
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        var rips = new[] { RipOf("Intro", 1, 100, album: "Album Remaster") };
        var preview = Preview(album, rips);
        var blocked = preview with { Plan = preview.Plan with { Blockers = [new ReplaceBlocker(EReplaceBlocker.AlbumNameTaken, "Album Remaster")] } };
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementPreviewResult(blocked, null, null));
        var viewModel = CreateViewModel();
        await viewModel.LoadAsync(10, RipFolder);

        Assert.True(viewModel.HasBlockers);
        Assert.False(viewModel.CanImport);

        viewModel.KeepCurrentName = true;

        Assert.False(viewModel.HasBlockers);
        Assert.True(viewModel.CanImport);

        viewModel.KeepCurrentName = false;

        Assert.True(viewModel.HasBlockers);
        Assert.False(viewModel.CanImport);
    }

    [Fact(DisplayName = "the_two_name_options_stay_opposite_and_notify_each_other")]
    public void UseRipName_IsTheOppositeOfKeepCurrentName()
    {
        // Arrange
        var viewModel = CreateViewModel();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        viewModel.UseRipName = false;

        // Assert
        Assert.True(viewModel.KeepCurrentName);
        Assert.Contains(nameof(ReplaceAlbumDialogViewModel.UseRipName), changed);

        viewModel.KeepCurrentName = false;

        Assert.True(viewModel.UseRipName);
    }

    [Fact(DisplayName = "a_rip_still_being_captured_shows_its_blocker_and_disables_replace")]
    public async Task LoadAsync_RipStillBeingCaptured_ShowsTheBlockerAndDisablesReplace()
    {
        // Arrange
        var album = AlbumOf([TrackOf(1, "Intro", 1, 100)]);
        var preview = Preview(album, [RipOf("Intro", 1, 100)]);
        var blocked = preview with { Plan = preview.Plan with { Blockers = [new ReplaceBlocker(EReplaceBlocker.RipCaptureInProgress)] } };
        _actions
            .Setup(a => a.PreviewReplacementAsync(10, RipFolder, It.IsAny<IReadOnlyDictionary<long, string?>>(), It.IsAny<RipFolderContent?>(), It.IsAny<bool>()))
            .ReturnsAsync(new AlbumReplacementPreviewResult(blocked, null, null));
        var viewModel = CreateViewModel();

        // Act
        await viewModel.LoadAsync(10, RipFolder);

        // Assert
        Assert.True(viewModel.HasBlockers);
        Assert.False(viewModel.CanImport);
        Assert.Equal(["replaceAlbumBlockerRipCaptureInProgress"], viewModel.Blockers);
    }
}