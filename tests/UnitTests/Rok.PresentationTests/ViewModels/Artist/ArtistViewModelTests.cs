using System.Windows.Input;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Albums.Services;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Artists.Services;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Features.Tags.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Messages;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Commons;
using Rok.Infrastructure.Files;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Album;
using Rok.ViewModels.Album.Services;
using Rok.ViewModels.Albums.Interfaces;
using Rok.ViewModels.Artist;
using Rok.ViewModels.Artist.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.LibraryHealth;
using Rok.ViewModels.Tracks.Interfaces;
using AlbumTagWriteOutcome = Rok.Application.Features.Albums.Edit.AlbumTagWriteOutcome;

namespace Rok.PresentationTests.ViewModels.Artist;

public class ArtistViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly Mock<IAlbumViewModelFactory> _albumFactory = new();
    private readonly Mock<ITrackViewModelFactory> _trackFactory = new();
    private readonly Mock<IArtistPicture> _artistPicture = new();
    private readonly Mock<IBackdropLoader> _backdropLoader = new();
    private readonly Mock<IDominantColorCalculator> _dominantColor = new();
    private readonly Mock<IArtistApiService> _apiService = new();
    private readonly Mock<IPlaylistMenuService> _playlistMenu = new();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();
    private readonly IMessenger _messenger = new Messenger();

    private sealed class RecordingNavigationService() : NavigationService(Mock.Of<ITelemetryClient>())
    {
        public List<long> NavigatedArtists { get; } = [];

        public override void NavigateToArtist(long artistId) => NavigatedArtists.Add(artistId);
    }

    private ArtistViewModel BuildViewModel(NavigationService? navigationService = null)
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns(string.Empty);
        _appOptions.SetupGet(o => o.CachePath).Returns(Path.GetTempPath());

        return new ArtistViewModel(
            _backdropLoader.Object,
            navigationService ?? new NavigationService(Mock.Of<ITelemetryClient>()),
            _player.Object,
            _dialogService.Object,
            _resources.Object,
            new ArtistDataLoader(_mediator, _albumFactory.Object, _trackFactory.Object, NullLogger<ArtistDataLoader>.Instance),
            new ArtistPictureService(_artistPicture.Object, NullLogger<ArtistPictureService>.Instance),
            _apiService.Object,
            new ArtistStatisticsService(_mediator),
            _dominantColor.Object,
            new ArtistEditService(_mediator, _dialogService.Object, _appOptions.Object, _resources.Object, new ArtistPictureService(_artistPicture.Object, NullLogger<ArtistPictureService>.Instance), Mock.Of<ITelemetryClient>(), NullLogger<ArtistEditService>.Instance),
            new BackdropPicture(_appOptions.Object, NullLogger<BackdropPicture>.Instance),
            _appOptions.Object,
            _playlistMenu.Object,
            _messenger,
            new ArtistMergeNotifier(_messenger),
            _telemetry.Object,
            NullLogger<ArtistViewModel>.Instance);
    }

    private static Dictionary<string, int> TrackCanExecuteChanged(ArtistViewModel sut)
    {
        Dictionary<string, int> raised = new();

        void Watch(string name, ICommand command)
        {
            raised[name] = 0;
            command.CanExecuteChanged += (_, _) => raised[name]++;
        }

        Watch(nameof(sut.ArtistOpenCommand), sut.ArtistOpenCommand);
        Watch(nameof(sut.GenreOpenCommand), sut.GenreOpenCommand);
        Watch(nameof(sut.ListenCommand), sut.ListenCommand);
        Watch(nameof(sut.ArtistFavoriteCommand), sut.ArtistFavoriteCommand);
        Watch(nameof(sut.OpenOfficialSiteCommand), sut.OpenOfficialSiteCommand);
        Watch(nameof(sut.EditArtistCommand), sut.EditArtistCommand);
        Watch(nameof(sut.SelectPictureCommand), sut.SelectPictureCommand);
        Watch(nameof(sut.OpenUrlCommand), sut.OpenUrlCommand);
        Watch(nameof(sut.OpenBiographyCommand), sut.OpenBiographyCommand);

        return raised;
    }

    private static void AssertEveryCommandIsEnabled(ArtistViewModel sut, bool expected)
    {
        Assert.Equal(expected, sut.ArtistOpenCommand.CanExecute(null));
        Assert.Equal(expected, sut.GenreOpenCommand.CanExecute(null));
        Assert.Equal(expected, sut.ListenCommand.CanExecute(null));
        Assert.Equal(expected, sut.ArtistFavoriteCommand.CanExecute(null));
        Assert.Equal(expected, sut.OpenOfficialSiteCommand.CanExecute(null));
        Assert.Equal(expected, sut.EditArtistCommand.CanExecute(null));
        Assert.Equal(expected, sut.SelectPictureCommand.CanExecute(null));
        Assert.Equal(expected, sut.OpenUrlCommand.CanExecute(null));
        Assert.Equal(expected, sut.OpenBiographyCommand.CanExecute(null));
    }

    [Fact(DisplayName = "when_the_artist_view_model_is_new_then_it_is_loading_and_every_command_is_disabled")]
    public void NewViewModel_ShouldBeLoading_WithEveryCommandDisabled()
    {
        // Arrange
        // Act
        ArtistViewModel sut = BuildViewModel();

        // Assert
        Assert.Equal(DetailLoadState.Loading, sut.LoadState);
        Assert.False(sut.IsNotFound);
        AssertEveryCommandIsEnabled(sut, false);
    }

    [Fact(DisplayName = "when_a_list_tile_calls_set_data_then_every_command_becomes_enabled")]
    public void SetData_ShouldEnableEveryCommand()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X" });

        // Assert
        Assert.Equal(DetailLoadState.Loaded, sut.LoadState);
        Assert.False(sut.IsNotFound);
        AssertEveryCommandIsEnabled(sut, true);
    }

    [Theory(DisplayName = "the_pending_rename_bar_shows_only_with_a_marker_and_writing_tags_on")]
    [InlineData(true, "Old", true)]
    [InlineData(true, null, false)]
    [InlineData(true, "", false)]
    [InlineData(false, "Old", false)]
    public void SetData_ShouldShowThePendingRenameBar_OnlyWithAMarkerAndTheOptionOn(bool writeTagsEnabled, string? pendingFrom, bool expected)
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(writeTagsEnabled);
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X", RenamePendingFrom = pendingFrom });

        // Assert
        Assert.Equal(expected, sut.ShowPendingRename);
        Assert.True(sut.ResumeRenameCommand.CanExecute(null));
    }

    [Theory(DisplayName = "merge_is_hidden_when_writing_tags_is_off_or_a_rename_is_pending")]
    [InlineData(true, null, true)]
    [InlineData(true, "", true)]
    [InlineData(false, null, false)]
    [InlineData(true, "Old", false)]
    [InlineData(false, "Old", false)]
    public void SetData_ShouldAllowTheMerge_OnlyWithTheOptionOnAndNoPendingRename(bool writeTagsEnabled, string? pendingFrom, bool expected)
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(writeTagsEnabled);
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X", RenamePendingFrom = pendingFrom });

        // Assert
        Assert.Equal(expected, sut.CanMerge);
        Assert.Equal(expected, sut.MergeWithCommand.CanExecute(null));
    }

    [Fact(DisplayName = "the_merge_command_is_disabled_until_the_artist_is_loaded")]
    public void NewViewModel_ShouldNotAllowTheMerge_WhileLoading()
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(true);

        // Act
        ArtistViewModel sut = BuildViewModel();

        // Assert
        Assert.False(sut.MergeWithCommand.CanExecute(null));
    }

    [Fact(DisplayName = "merging_the_displayed_artist_away_navigates_to_the_target")]
    public async Task MergeWith_WhenTheDisplayedArtistDisappears_ShouldNavigateToTheTarget()
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        ArtistMergeOutcome outcome = new(EArtistRenameState.Completed, 9, "Target", [], [], [4], 7, [21], [22, 23]);
        _dialogService
            .Setup(d => d.ShowMergeArtistsAsync(It.IsAny<ArtistMergeDialogRequest>(), It.IsAny<ArtistMergeDialogActions>()))
            .ReturnsAsync(outcome);
        RecordingNavigationService navigation = new();
        ArtistViewModel sut = BuildViewModel(navigation);
        sut.SetData(new ArtistDto { Id = 7, Name = "Source" });
        List<(string Kind, long Id, ActionType Action)> sent = [];
        _messenger.Subscribe<ArtistUpdateMessage>(m => sent.Add(("artist", m.Id, m.Action)));
        _messenger.Subscribe<AlbumUpdateMessage>(m => sent.Add(("album", m.Id, m.Action)));
        _messenger.Subscribe<PlaylistUpdatedMessage>(m => sent.Add(("playlist", m.Id, m.Action)));

        // Act
        await sut.MergeWithCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal([9L], navigation.NavigatedArtists);
        Assert.Contains(("artist", 7L, ActionType.Delete), sent);
        Assert.Contains(("artist", 9L, ActionType.Update), sent);
        Assert.Contains(("album", 21L, ActionType.Delete), sent);
        Assert.Contains(("album", 22L, ActionType.Update), sent);
        Assert.Contains(("album", 23L, ActionType.Update), sent);
        Assert.Contains(("playlist", 4L, ActionType.Update), sent);
        Assert.Empty(_mediator.Sent<GetArtistByIdRequest>());
        _apiService.Verify(a => a.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "merging_another_artist_into_the_displayed_one_reloads_it_without_navigating_or_calling_the_api")]
    public async Task MergeWith_WhenTheDisplayedArtistStays_ShouldReloadItWithoutTheApi()
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        ArtistMergeOutcome outcome = new(EArtistRenameState.Partial, 7, "Kept", [], [], [], 9, [], [31]);
        _dialogService
            .Setup(d => d.ShowMergeArtistsAsync(It.IsAny<ArtistMergeDialogRequest>(), It.IsAny<ArtistMergeDialogActions>()))
            .ReturnsAsync(outcome);
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>().Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 7, Name = "Kept", RenamePendingFrom = "Other" }));
        _mediator.Setup<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>().Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>().Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        RecordingNavigationService navigation = new();
        ArtistViewModel sut = BuildViewModel(navigation);
        sut.SetData(new ArtistDto { Id = 7, Name = "Kept" });

        // Act
        await sut.MergeWithCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(navigation.NavigatedArtists);
        Assert.Single(_mediator.Sent<GetArtistByIdRequest>());
        Assert.Equal("Kept", sut.Artist.Name);
        Assert.False(sut.CanMerge);
        Assert.True(sut.ShowPendingRename);
        _apiService.Verify(a => a.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory(DisplayName = "a_blocked_or_cancelled_merge_changes_nothing_on_the_page")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MergeWith_WhenNothingWasMerged_ShouldSendNoMessage(bool blocked)
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        ArtistMergeOutcome? outcome = blocked ? new ArtistMergeOutcome(EArtistRenameState.Blocked, 9, "Target", [], [], [], 0, [], []) : null;
        _dialogService
            .Setup(d => d.ShowMergeArtistsAsync(It.IsAny<ArtistMergeDialogRequest>(), It.IsAny<ArtistMergeDialogActions>()))
            .ReturnsAsync(outcome);
        RecordingNavigationService navigation = new();
        ArtistViewModel sut = BuildViewModel(navigation);
        sut.SetData(new ArtistDto { Id = 7, Name = "Source" });
        int messages = 0;
        _messenger.Subscribe<ArtistUpdateMessage>(_ => messages++);

        // Act
        await sut.MergeWithCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(0, messages);
        Assert.Empty(navigation.NavigatedArtists);
        Assert.Empty(_mediator.Sent<GetArtistByIdRequest>());
    }

    [Theory(DisplayName = "a_resumed_rename_refills_empty_api_fields_after_a_completed_or_partial_outcome")]
    [InlineData(EArtistRenameState.Completed)]
    [InlineData(EArtistRenameState.Partial)]
    public async Task ResumeRename_ShouldResyncTheApiInFillEmptyOnlyMode(EArtistRenameState state)
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _mediator.Setup<GetArtistRenamePreviewRequest, Result<ArtistRenamePreview>>()
                 .Returns(Result<ArtistRenamePreview>.Ok(new ArtistRenamePreview(7, "Old", "Artist X", 3, 1, [], null, true)));
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 7, Name = "Artist X" }));
        _mediator.Setup<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        _dialogService
            .Setup(d => d.ShowRenameArtistAsync(It.IsAny<ArtistRenamePreview>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<ArtistRenameAttempt>>>()))
            .ReturnsAsync(new ArtistRenameOutcome(state, "Artist X", [], [], []));
        _apiService
            .Setup(a => a.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ArtistApiUpdateResult.None);
        ArtistViewModel sut = BuildViewModel();
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X", RenamePendingFrom = "Old" });

        // Act
        await sut.ResumeRenameCommand.ExecuteAsync(null);

        // Assert
        _apiService.Verify(a => a.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory(DisplayName = "the_refresh_command_is_disabled_on_a_locked_artist")]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SetData_ShouldAllowTheRefresh_OnlyOnAnUnlockedArtist(bool isLock, bool expected)
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X", IsLock = isLock });

        // Assert
        Assert.Equal(expected, sut.RefreshFromApiCommand.CanExecute(null));
    }

    [Fact(DisplayName = "the_refresh_command_is_disabled_until_the_artist_is_loaded")]
    public void NewViewModel_ShouldNotAllowTheRefresh_WhileLoading()
    {
        // Arrange
        // Act
        ArtistViewModel sut = BuildViewModel();

        // Assert
        Assert.False(sut.RefreshFromApiCommand.CanExecute(null));
    }

    [Fact(DisplayName = "refreshing_from_the_api_calls_the_forced_refresh_and_counts_it")]
    public async Task RefreshFromApi_ShouldCallTheRefreshAndCaptureTheEvent()
    {
        // Arrange
        _apiService
            .Setup(a => a.RefreshArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ArtistApiUpdateResult.None);
        ArtistViewModel sut = BuildViewModel();
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X" });

        // Act
        await sut.RefreshFromApiCommand.ExecuteAsync(null);

        // Assert
        _apiService.Verify(a => a.RefreshArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<CancellationToken>()), Times.Once);
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistRefreshed", It.IsAny<Dictionary<string, object>?>()), Times.Once);
    }

    [Theory(DisplayName = "the_pending_tag_write_bar_shows_only_with_a_pending_write_and_writing_tags_on")]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task LoadDataAsync_ShouldShowThePendingTagWriteBar_OnlyWithAPendingWriteAndTheOptionOn(bool pending, bool writeTagsEnabled, bool expected)
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(writeTagsEnabled);
        SetupArtistLoad();
        _mediator.Setup<GetArtistPendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(pending));
        ArtistViewModel sut = BuildViewModel();

        // Act
        await sut.LoadDataAsync(7, loadAlbums: true, loadTracks: true, fetchApi: false);

        // Assert
        Assert.Equal(pending, sut.HasPendingTagWrite);
        Assert.Equal(expected, sut.ShowPendingTagWrite);
        Assert.True(sut.ResumeTagWriteCommand.CanExecute(null));
    }

    [Fact(DisplayName = "resuming_a_pending_genre_write_sends_the_resume_request_and_refreshes_the_page")]
    public async Task ResumeTagWrite_WhenCompleted_ShouldSendTheRequestAndNotifyTheArtistAndItsAlbums()
    {
        // Arrange
        _appOptions.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        SetupArtistLoad(new AlbumDto { Id = 31, Name = "First" }, new AlbumDto { Id = 32, Name = "Second" });
        _albumFactory.Setup(f => f.Create()).Returns(BuildAlbumViewModel);
        _mediator.Setup<GetArtistPendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResumeArtistTagWriteRequest, Result<AlbumTagWriteOutcome>>()
                 .Returns(Result<AlbumTagWriteOutcome>.Ok(new AlbumTagWriteOutcome(EArtistRenameState.Completed, 0, [], [], [7], [])));
        _dialogService
            .Setup(d => d.ShowAlbumTagWriteAsync(It.IsAny<AlbumTagWritePrompt>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>()))
            .Returns<AlbumTagWritePrompt, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>(async (_, attempt) => (await attempt(new Progress<ArtistRenameProgress>())).Outcome);
        ArtistViewModel sut = BuildViewModel();
        await sut.LoadDataAsync(7, loadAlbums: true, loadTracks: true, fetchApi: false);
        List<(string Kind, long Id)> sent = [];
        _messenger.Subscribe<ArtistUpdateMessage>(m => sent.Add(("artist", m.Id)));
        _messenger.Subscribe<AlbumUpdateMessage>(m => sent.Add(("album", m.Id)));

        // Act
        await sut.ResumeTagWriteCommand.ExecuteAsync(null);

        // Assert
        Assert.Single(_mediator.Sent<ResumeArtistTagWriteRequest>());
        Assert.False(sut.HasPendingTagWrite);
        Assert.Contains(("artist", 7L), sent);
        Assert.Contains(("album", 31L), sent);
        Assert.Contains(("album", 32L), sent);
    }

    [Fact(DisplayName = "when_the_artist_is_locked_in_place_the_refresh_command_raises_can_execute_changed")]
    public void SetData_ShouldRaiseTheRefreshCanExecuteChanged_WhenTheArtistChanges()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        int raised = 0;
        sut.RefreshFromApiCommand.CanExecuteChanged += (_, _) => raised++;

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X", IsLock = true });

        // Assert
        Assert.True(raised > 0);
        Assert.False(sut.RefreshFromApiCommand.CanExecute(null));
    }

    private AlbumViewModel BuildAlbumViewModel()
    {
        return new AlbumViewModel(
            _backdropLoader.Object,
            Mock.Of<ILastFmClient>(),
            new NavigationService(Mock.Of<ITelemetryClient>()),
            _player.Object,
            _resources.Object,
            new AlbumDataLoader(_mediator, _trackFactory.Object, NullLogger<AlbumDataLoader>.Instance),
            new AlbumPictureService(Mock.Of<IAlbumPicture>(), NullLogger<AlbumPictureService>.Instance),
            Mock.Of<IAlbumApiService>(),
            new AlbumStatisticsService(_mediator),
            _dominantColor.Object,
            new AlbumEditService(_mediator, _dialogService.Object, _appOptions.Object, _resources.Object, Mock.Of<ITelemetryClient>(), NullLogger<AlbumEditService>.Instance),
            new AlbumReplaceService(Mock.Of<ILibraryHealthActions>(), _resources.Object, Microsoft.Extensions.Options.Options.Create(new FeatureOptions())),
            _appOptions.Object,
            Mock.Of<ITitleCasingService>(),
            _dialogService.Object,
            _playlistMenu.Object,
            _messenger,
            TimeProvider.System,
            Mock.Of<ITelemetryClient>(),
            NullLogger<AlbumViewModel>.Instance);
    }

    private void SetupArtistLoad(params AlbumDto[] albums)
    {
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 7, Name = "Artist X" }));
        _mediator.Setup<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(albums.ToList()));
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        _mediator.Setup<GetAllTagsRequest, IEnumerable<TagDto>>()
                 .Returns(new List<TagDto>());
    }

    [Fact(DisplayName = "when_the_artist_is_not_found_then_the_state_is_not_found_and_commands_stay_disabled")]
    public async Task LoadDataAsync_ShouldReportNotFound_WhenArtistIsMissing()
    {
        // Arrange
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Fail(NotFoundError.ForEntity("Artist", 7L)));
        ArtistViewModel sut = BuildViewModel();

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal(DetailLoadState.NotFound, sut.LoadState);
        Assert.True(sut.IsNotFound);
        AssertEveryCommandIsEnabled(sut, false);
    }

    [Fact(DisplayName = "when_the_artist_loads_then_every_command_becomes_enabled")]
    public async Task LoadDataAsync_ShouldEnableEveryCommand_WhenArtistIsFound()
    {
        // Arrange
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 7, Name = "Artist X" }));
        _mediator.Setup<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        _mediator.Setup<GetAllTagsRequest, IEnumerable<TagDto>>()
                 .Returns(new List<TagDto>());
        ArtistViewModel sut = BuildViewModel();

        // Act
        await sut.LoadDataAsync(7, loadAlbums: true, loadTracks: true, fetchApi: false);

        // Assert
        Assert.Equal(DetailLoadState.Loaded, sut.LoadState);
        Assert.False(sut.IsNotFound);
        Assert.True(sut.HasNoAlbums);
        Assert.True(sut.HasNoTracks);
        AssertEveryCommandIsEnabled(sut, true);
    }

    [Fact(DisplayName = "when_the_artist_loads_then_every_command_raises_can_execute_changed")]
    public async Task LoadDataAsync_ShouldRaiseCanExecuteChanged_OnEveryCommand()
    {
        // Arrange
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 7, Name = "Artist X" }));
        _mediator.Setup<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        _mediator.Setup<GetAllTagsRequest, IEnumerable<TagDto>>()
                 .Returns(new List<TagDto>());
        ArtistViewModel sut = BuildViewModel();
        Dictionary<string, int> raised = TrackCanExecuteChanged(sut);

        // Act
        await sut.LoadDataAsync(7, loadAlbums: true, loadTracks: true, fetchApi: false);

        // Assert
        // The predicate alone is not enough: a command missing its NotifyCanExecuteChangedFor
        // attribute would still report CanExecute true, yet its button would stay greyed out.
        Assert.All(raised, entry => Assert.True(entry.Value > 0, entry.Key));
    }

    [Fact(DisplayName = "when_the_artist_is_not_loaded_then_the_empty_states_stay_hidden")]
    public async Task EmptyStates_ShouldBeFalse_UntilTheArtistIsLoaded()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        bool albumsWhileLoading = sut.HasNoAlbums;
        bool tracksWhileLoading = sut.HasNoTracks;

        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Fail(NotFoundError.ForEntity("Artist", 7L)));
        await sut.LoadDataAsync(7);

        // Assert
        Assert.False(albumsWhileLoading);
        Assert.False(tracksWhileLoading);
        Assert.False(sut.HasNoAlbums);
        Assert.False(sut.HasNoTracks);
    }

    [Fact(DisplayName = "when_the_artist_loads_then_the_artist_and_its_computed_properties_are_notified")]
    public async Task LoadDataAsync_ShouldNotifyArtistAndComputedProperties()
    {
        // Arrange
        _mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
                 .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 7, Name = "Artist X", TrackCount = 12, FormedYear = 1970 }));
        _mediator.Setup<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        _mediator.Setup<GetAllTagsRequest, IEnumerable<TagDto>>()
                 .Returns(new List<TagDto>());
        ArtistViewModel sut = BuildViewModel();
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        // Act
        await sut.LoadDataAsync(7, loadAlbums: true, loadTracks: true, fetchApi: false);

        // Assert
        Assert.Contains(nameof(sut.Artist), raised);
        Assert.Contains(nameof(sut.SubTitle), raised);
        Assert.Contains(nameof(sut.ActiveYears), raised);
        Assert.Contains(nameof(sut.DurationTotal), raised);
        Assert.Contains(nameof(sut.Tags), raised);
    }

    [Fact(DisplayName = "when_a_list_tile_calls_set_data_then_the_artist_is_notified")]
    public void SetData_ShouldNotifyArtist()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Artist X" });

        // Assert
        Assert.Contains(nameof(sut.Artist), raised);
    }

    [Fact(DisplayName = "when_the_artist_has_albums_tracks_and_a_duration_then_the_header_summary_joins_them")]
    public void HeaderSummary_ShouldJoinAlbumsTracksAndDuration()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("artistSummaryAlbums")).Returns("{0} albums");
        _resources.Setup(r => r.GetString("listeningSummaryTracks")).Returns("{0} tracks");
        _resources.Setup(r => r.GetString("listeningSummaryHoursMinutes")).Returns("{0} h {1} min");

        // Act
        sut.SetData(new ArtistDto { Id = 7, AlbumCount = 5, TrackCount = 60, TotalDurationSeconds = 13800 });

        // Assert
        Assert.Equal("5 albums · 60 tracks · 3 h 50 min", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_artist_has_a_single_album_then_the_header_summary_uses_the_singular")]
    public void HeaderSummary_ShouldUseTheSingular_WhenTheArtistHasOneAlbum()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("artistSummaryAlbum")).Returns("{0} album");

        // Act
        sut.SetData(new ArtistDto { Id = 7, AlbumCount = 1 });

        // Assert
        Assert.Equal("1 album", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_artist_has_an_album_and_a_best_of_then_the_header_summary_lists_both")]
    public void HeaderSummary_ShouldListTheBestOf_WhenTheArtistHasOne()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("artistSummaryAlbum")).Returns("{0} album");
        _resources.Setup(r => r.GetString("artistSummaryBestOf")).Returns("{0} best of");

        // Act
        sut.SetData(new ArtistDto { Id = 7, AlbumCount = 1, BestofCount = 1 });

        // Assert
        Assert.Equal("1 album, 1 best of", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_artist_has_several_lives_and_compilations_then_the_header_summary_uses_the_plurals")]
    public void HeaderSummary_ShouldUseThePlurals_WhenTheArtistHasSeveralLivesAndCompilations()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("artistSummaryAlbums")).Returns("{0} albums");
        _resources.Setup(r => r.GetString("artistSummaryLives")).Returns("{0} live albums");
        _resources.Setup(r => r.GetString("artistSummaryCompilations")).Returns("{0} compilations");

        // Act
        sut.SetData(new ArtistDto { Id = 7, AlbumCount = 3, LiveCount = 2, CompilationCount = 4 });

        // Assert
        Assert.Equal("3 albums, 2 live albums, 4 compilations", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_artist_has_only_a_best_of_then_the_header_summary_shows_it")]
    public void HeaderSummary_ShouldShowTheBestOf_WhenTheArtistHasNoStudioAlbum()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("artistSummaryBestOf")).Returns("{0} best of");

        // Act
        sut.SetData(new ArtistDto { Id = 7, BestofCount = 1 });

        // Assert
        Assert.Equal("1 best of", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_artist_has_nothing_to_count_then_the_header_summary_is_empty")]
    public void HeaderSummary_ShouldBeEmpty_WhenTheArtistHasNothingToCount()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7 });

        // Assert
        Assert.Equal(string.Empty, sut.HeaderSummary);
    }

    [Theory(DisplayName = "when_the_artist_has_a_genre_id_and_a_name_then_the_genre_chip_is_shown")]
    [InlineData(5L, "Rock", true)]
    [InlineData(5L, "", false)]
    [InlineData(null, "Rock", false)]
    public void HasGenre_ShouldRequireAnIdAndAName(long? genreId, string genreName, bool expected)
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, GenreId = genreId, GenreName = genreName });

        // Assert
        Assert.Equal(expected, sut.HasGenre);
    }

    [Theory(DisplayName = "when_the_artist_has_a_country_code_then_the_country_flag_is_shown")]
    [InlineData("GB", true)]
    [InlineData("", false)]
    public void HasCountry_ShouldFollowTheCountryCode(string countryCode, bool expected)
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, CountryCode = countryCode });

        // Assert
        Assert.Equal(expected, sut.HasCountry);
    }

    [Theory(DisplayName = "when_the_artist_has_at_least_one_link_then_the_links_menu_is_shown")]
    [InlineData("https://example.org", true)]
    [InlineData("  ", false)]
    [InlineData(null, false)]
    public void HasLinks_ShouldBeTrue_WhenAtLeastOneLinkIsKnown(string? lastFmUrl, bool expected)
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();

        // Act
        sut.SetData(new ArtistDto { Id = 7, LastFmUrl = lastFmUrl });

        // Assert
        Assert.Equal(expected, sut.HasLinks);
    }

    [Fact(DisplayName = "when_the_artist_is_a_favorite_then_the_favorite_label_offers_to_remove_it")]
    public void ArtistFavoriteLabel_ShouldOfferToRemove_WhenTheArtistIsAFavorite()
    {
        // Arrange
        ArtistViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("listeningFavoriteAdd")).Returns("Add {0}");
        _resources.Setup(r => r.GetString("listeningFavoriteRemove")).Returns("Remove {0}");

        // Act
        sut.SetData(new ArtistDto { Id = 7, Name = "Fleetwood Mac", IsFavorite = true });

        // Assert
        Assert.Equal("Remove Fleetwood Mac", sut.ArtistFavoriteLabel);
    }
}