using Moq;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth.Replace;

public class AlbumReplacementServiceTests
{
    private const long AlbumId = 5;
    private const string RipFolder = "D:\\Rips\\Album";
    private const string Folder = "D:\\Music\\Album";

    private static readonly IReadOnlyDictionary<long, string?> NoForced = new Dictionary<long, string?>();

    private readonly Mock<IAlbumReplacementRepository> _repository = new();
    private readonly Mock<IRipFolderReader> _reader = new();
    private readonly Mock<ICoverReader> _covers = new();
    private readonly Mock<IAlbumPicture> _picture = new();
    private readonly Mock<IAlbumReplacementExecutor> _executor = new();
    private readonly Mock<IFolderResolver> _folders = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IImport> _import = new();
    private readonly LibraryWriteGate _gate = new();
    private readonly List<string> _calls = [];
    private readonly AlbumReplacementService _sut;

    private ReplaceAlbumPlan? _executedPlan;
    private bool _gateFreeAtImportStart;

    public AlbumReplacementServiceTests()
    {
        _repository.Setup(r => r.GetAlbumAsync(AlbumId, It.IsAny<CancellationToken>())).ReturnsAsync(Album());
        _repository.Setup(r => r.RecordAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<CancellationToken>()))
            .Callback<ReplaceAlbumPlan, CancellationToken>((_, _) => _calls.Add("record"))
            .Returns(Task.CompletedTask);
        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(Content());
        _options.SetupGet(o => o.LibraryTokens).Returns([]);
        _player.Setup(p => p.GetQueue()).Returns([]);
        _player.Setup(p => p.Stop(true)).Callback(() => _calls.Add("stop"));
        _executor.Setup(e => e.PrepareAndPlaceAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<ReplacementPlacement>(), It.IsAny<CancellationToken>()))
            .Callback<ReplaceAlbumPlan, ReplacementPlacement, CancellationToken>((plan, _, _) =>
            {
                _executedPlan = plan;
                _calls.Add("prepare");
            })
            .Returns(Task.CompletedTask);
        _executor.Setup(e => e.RollbackAsync(It.IsAny<ReplacementPlacement>(), It.IsAny<CancellationToken>()))
            .Callback<ReplacementPlacement, CancellationToken>((_, _) => _calls.Add("rollback"))
            .ReturnsAsync([]);
        _executor.Setup(e => e.FinishAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<ReplacementPlacement>(), It.IsAny<CancellationToken>()))
            .Callback<ReplaceAlbumPlan, ReplacementPlacement, CancellationToken>((_, _, _) => _calls.Add("finish"))
            .ReturnsAsync(["a warning"]);
        _import.Setup(i => i.Start(0)).Callback<int>(_ =>
        {
            _calls.Add("import");

            if (_gate.TryEnter(out IDisposable? lease))
            {
                _gateFreeAtImportStart = true;
                lease.Dispose();
            }
        });

        AlbumReplacementRunner runner = new(_executor.Object, _repository.Object);

        _sut = new AlbumReplacementService(_repository.Object, _reader.Object, _covers.Object, _picture.Object, runner, _folders.Object, _options.Object, _fileSystem.Object, _player.Object, _import.Object, _gate);
    }

    private static LibraryAlbum Album()
    {
        LibraryTrack one = new(1, "Song One", 1, 200, 128000, $"{Folder}\\01.mp3", "Artist", "Rock");
        LibraryTrack two = new(2, "Song Two", 2, 180, 128000, $"{Folder}\\02.mp3", "Artist", "Rock");

        return new LibraryAlbum(AlbumId, "Album", "Artist", "Rock", false, [one, two]);
    }

    private static RipFile Rip(string name, string title, int number, string album = "Album") =>
        new($"{RipFolder}\\{name}", title, number, 200, 320000, "Artist", album);

    private static RipFolderContent Content(string album = "Album") =>
        new([Rip("01.flac", "Song One", 1, album), Rip("02.flac", "Song Two", 2, album)], []);

    private async Task<string> ConfirmedKeyAsync(IReadOnlyDictionary<long, string?>? forced = null)
    {
        Result<AlbumReplacementPreview> preview = await _sut.PreviewAsync(AlbumId, RipFolder, forced ?? NoForced, false, null, CancellationToken.None);

        return preview.Value.PlanKey;
    }

    private static TrackDto InAlbum(long albumId) => new() { Id = 99, AlbumId = albumId };

    [Fact(DisplayName = "preview_returns_the_plan_its_key_and_the_quality_before_and_after")]
    public async Task PreviewAsync_RipWithHigherBitrate_ReturnsPlanKeyAndRanges()
    {
        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(2, result.Value.Plan.Replacements.Count);
        Assert.Equal(ReplaceAlbumPlanner.PlanKey(result.Value.Plan), result.Value.PlanKey);
        Assert.Equal(new BitrateRange(128, 128), result.Value.Before);
        Assert.Equal(new BitrateRange(320, 320), result.Value.After);
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "preview_with_cached_rips_does_not_read_the_folder_again")]
    public async Task PreviewAsync_CachedRips_SkipsTheReader()
    {
        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, Content(), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        _reader.Verify(r => r.ReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "preview_of_an_unknown_album_is_not_found")]
    public async Task PreviewAsync_UnknownAlbum_ReturnsNotFound()
    {
        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(404, RipFolder, NoForced, false, null, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("album.not_found");
    }

    [Fact(DisplayName = "preview_blocks_when_the_rip_album_name_is_taken_by_another_album_of_the_artist")]
    public async Task PreviewAsync_RipNameTaken_AddsAlbumNameTakenBlocker()
    {
        // Arrange
        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(Content("Album Remastered"));
        _repository.Setup(r => r.IsAlbumNameTakenAsync(AlbumId, "Album Remastered", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Contains(result.Value.Plan.Blockers, b => b.Kind == EReplaceBlocker.AlbumNameTaken);
        Assert.False(result.Value.Plan.CanApply);
    }

    [Fact(DisplayName = "apply_is_refused_as_busy_while_an_import_is_running")]
    public async Task ApplyAsync_ImportInProgress_ReturnsBusyAndRunsNothing()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.replace.busy");
        Assert.Empty(_calls);
        _import.Verify(i => i.Start(It.IsAny<int>()), Times.Never);
    }

    [Fact(DisplayName = "apply_is_refused_as_busy_while_the_write_gate_is_held")]
    public async Task ApplyAsync_GateHeld_ReturnsBusyAndRunsNothing()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        Assert.True(_gate.TryEnter(out IDisposable? held));

        // Act
        Result<AlbumReplacementOutcome> result;

        using (held)
            result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("album.replace.busy");
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "apply_fails_with_plan_changed_when_the_key_differs_and_the_executor_is_not_called")]
    public async Task ApplyAsync_StaleKey_ReturnsPlanChanged()
    {
        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, "stale", CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.replace.plan_changed");
        _executor.Verify(e => e.PrepareAndPlaceAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<ReplacementPlacement>(), It.IsAny<CancellationToken>()), Times.Never);
        _import.Verify(i => i.Start(It.IsAny<int>()), Times.Never);
    }

    [Fact(DisplayName = "apply_with_a_blocked_plan_fails_as_blocked")]
    public async Task ApplyAsync_BlockedPlan_ReturnsBlocked()
    {
        // Arrange
        _repository.Setup(r => r.GetAlbumAsync(AlbumId, It.IsAny<CancellationToken>())).ReturnsAsync(Album() with { HasPendingTagWrites = true });

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, "any", CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("album.replace.blocked");
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "apply_hands_the_forced_pairing_to_the_executor")]
    public async Task ApplyAsync_ForcedPairing_IsInThePlanGivenToTheExecutor()
    {
        // Arrange
        RipFile odd = Rip("07.flac", "Something Else", 7);
        RipFile second = Rip("02.flac", "Song Two", 2);

        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(new RipFolderContent([second, odd], []));

        Dictionary<long, string?> forced = new() { [1] = odd.Path };
        string key = await ConfirmedKeyAsync(forced);

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, forced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.NotNull(_executedPlan);
        Assert.Contains(_executedPlan.Replacements, r => r.Track.Id == 1 && r.Rip.Path == odd.Path);
    }

    [Fact(DisplayName = "apply_blocks_when_the_chosen_album_name_is_taken_by_another_album_of_the_artist")]
    public async Task ApplyAsync_ChosenNameTaken_ReturnsBlockedWithoutRunning()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _repository.Setup(r => r.IsAlbumNameTakenAsync(AlbumId, "Chosen", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, "Chosen", false, key, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("album.replace.blocked");
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "apply_with_the_current_name_kept_goes_through_when_the_rip_name_is_taken")]
    public async Task ApplyAsync_RipNameTakenButCurrentNameKept_Applies()
    {
        // Arrange
        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(Content("Album Remastered"));
        _repository.Setup(r => r.IsAlbumNameTakenAsync(AlbumId, "Album Remastered", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        string key = await ConfirmedKeyAsync();

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, "Album", false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("Album", _executedPlan!.NewAlbumName);
        Assert.Empty(_executedPlan.Blockers);
    }

    [Fact(DisplayName = "apply_stops_the_playback_before_the_executor_when_the_current_track_is_from_the_album")]
    public async Task ApplyAsync_CurrentTrackInAlbum_StopsBeforeTheExecutor()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _player.SetupGet(p => p.CurrentTrack).Returns(InAlbum(AlbumId));

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.True(_calls.IndexOf("stop") >= 0 && _calls.IndexOf("stop") < _calls.IndexOf("prepare"));
    }

    [Fact(DisplayName = "apply_stops_the_playback_when_the_preloaded_next_track_is_from_the_album")]
    public async Task ApplyAsync_NextTrackInAlbum_StopsBeforeTheExecutor()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _player.SetupGet(p => p.CurrentTrack).Returns(InAlbum(1));
        _player.Setup(p => p.GetQueue()).Returns([InAlbum(AlbumId)]);

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.True(_calls.IndexOf("stop") >= 0 && _calls.IndexOf("stop") < _calls.IndexOf("prepare"));
    }

    [Fact(DisplayName = "apply_does_not_stop_the_playback_when_current_and_next_tracks_are_from_another_album")]
    public async Task ApplyAsync_OtherAlbumPlaying_DoesNotStop()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _player.SetupGet(p => p.CurrentTrack).Returns(InAlbum(1));
        _player.Setup(p => p.GetQueue()).Returns([InAlbum(2)]);

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        _player.Verify(p => p.Stop(It.IsAny<bool>()), Times.Never);
    }

    [Fact(DisplayName = "apply_starts_the_import_after_the_gate_is_released_and_returns_the_warnings")]
    public async Task ApplyAsync_Success_StartsImportAfterTheGateIsReleased()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.True(result.Value.Applied);
        Assert.Equal(["a warning"], result.Value.Warnings);
        Assert.Equal(["prepare", "record", "finish", "import"], _calls);
        Assert.True(_gateFreeAtImportStart);
        _import.Verify(i => i.Start(0), Times.Once);
    }

    [Fact(DisplayName = "apply_that_fails_rolls_back_fails_with_replace_failed_and_starts_no_import")]
    public async Task ApplyAsync_ExecutorFails_ReturnsFailedAndStartsNoImport()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _executor.Setup(e => e.PrepareAndPlaceAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<ReplacementPlacement>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("disk full"));

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("album.replace.failed");
        Assert.Contains("rollback", _calls);
        _import.Verify(i => i.Start(It.IsAny<int>()), Times.Never);
    }

    [Fact(DisplayName = "an_error_while_finishing_the_files_after_the_commit_is_a_warning_not_a_failure")]
    public async Task ApplyAsync_FinishThrows_IsAppliedWithAWarningAndStartsTheImport()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();

        _executor.Setup(e => e.FinishAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<ReplacementPlacement>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("recycle bin unavailable"));

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.True(result.Value.Applied);
        Assert.Contains("recycle bin unavailable", Assert.Single(result.Value.Warnings));
        Assert.DoesNotContain("rollback", _calls);
        _import.Verify(i => i.Start(0), Times.Once);
    }

    [Fact(DisplayName = "preview_offers_the_rip_cover_with_the_size_of_the_current_one")]
    public async Task PreviewAsync_RipHasCover_ReturnsTheCoverChoice()
    {
        // Arrange
        AlbumCover rip = new($"{RipFolder}\\cover.jpg", 1200, 1200, 400_000);
        AlbumCover current = new($"{Folder}\\cover.jpg", 2000, 2000, 1_500_000);
        _covers.Setup(c => c.FindRipCoverAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(rip);
        _picture.Setup(p => p.PictureFileExists(Folder)).Returns(true);
        _picture.Setup(p => p.GetPictureFile(Folder)).Returns(current.Path);
        _covers.Setup(c => c.ReadAsync(current.Path, It.IsAny<CancellationToken>())).ReturnsAsync(current);

        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(new CoverChoice(rip, current), result.Value.Cover);
    }

    [Fact(DisplayName = "preview_without_a_rip_cover_offers_no_cover_choice")]
    public async Task PreviewAsync_NoRipCover_ReturnsNoCoverChoice()
    {
        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Null(result.Value.Cover);
    }

    [Theory(DisplayName = "apply_copies_the_rip_cover_only_when_asked")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApplyAsync_CopyCover_SetsTheCoverOfThePlan(bool copyCover)
    {
        // Arrange
        AlbumCover rip = new($"{RipFolder}\\cover.jpg", 1200, 1200, 400_000);
        _covers.Setup(c => c.FindRipCoverAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(rip);
        string key = await ConfirmedKeyAsync();

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, copyCover, key, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(copyCover ? new CoverCopy(rip.Path, Folder) : null, _executedPlan!.Cover);
    }

    [Fact(DisplayName = "apply_is_refused_as_blocked_while_the_rip_is_still_being_captured")]
    public async Task ApplyAsync_RipStillBeingCaptured_ReturnsBlockedWithoutRunning()
    {
        // Arrange
        RipFolderContent partialRip = new([Rip("01.flac", "Song One", 1)], []) { CaptureInProgress = true };
        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(partialRip);
        Result<AlbumReplacementPreview> preview = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, true, null, CancellationToken.None);

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, true, null, false, preview.Value.PlanKey, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("album.replace.blocked");
        Assert.Empty(_calls);
        _import.Verify(i => i.Start(It.IsAny<int>()), Times.Never);
    }

    [Fact(DisplayName = "preview_blocks_when_the_rip_is_still_being_captured")]
    public async Task PreviewAsync_RipStillBeingCaptured_AddsRipCaptureInProgressBlocker()
    {
        // Arrange
        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(Content() with { CaptureInProgress = true });

        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Contains(result.Value.Plan.Blockers, b => b.Kind == EReplaceBlocker.RipCaptureInProgress);
        Assert.False(result.Value.Plan.CanApply);
    }

    [Fact(DisplayName = "preview_with_cached_rips_still_being_captured_is_blocked")]
    public async Task PreviewAsync_CachedRipsStillBeingCaptured_AddsBlockerWithoutReading()
    {
        // Act
        Result<AlbumReplacementPreview> result = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, Content() with { CaptureInProgress = true }, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Contains(result.Value.Plan.Blockers, b => b.Kind == EReplaceBlocker.RipCaptureInProgress);
        _reader.Verify(r => r.ReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "apply_is_refused_as_blocked_when_the_capture_starts_after_the_preview")]
    public async Task ApplyAsync_CaptureStartsAfterThePreview_ReturnsBlockedWithoutRunning()
    {
        // Arrange
        string key = await ConfirmedKeyAsync();
        _reader.Setup(r => r.ReadAsync(RipFolder, It.IsAny<CancellationToken>())).ReturnsAsync(Content() with { CaptureInProgress = true });

        // Act
        Result<AlbumReplacementOutcome> result = await _sut.ApplyAsync(AlbumId, RipFolder, NoForced, false, null, false, key, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("album.replace.blocked");
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "the_capture_blocker_leaves_the_plan_key_unchanged")]
    public async Task PreviewAsync_CaptureInProgress_KeepsThePlanKey()
    {
        // Act
        Result<AlbumReplacementPreview> idle = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, Content(), CancellationToken.None);
        Result<AlbumReplacementPreview> capturing = await _sut.PreviewAsync(AlbumId, RipFolder, NoForced, false, Content() with { CaptureInProgress = true }, CancellationToken.None);

        // Assert
        Assert.Equal(idle.Value.PlanKey, capturing.Value.PlanKey);
        Assert.Empty(idle.Value.Plan.Blockers);
    }
}