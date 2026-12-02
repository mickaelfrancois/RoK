using System.Runtime.CompilerServices;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Player;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Playlist;
using Rok.ViewModels.Playlist.Services;
using Rok.ViewModels.Track;
using Rok.ViewModels.Tracks.Interfaces;

namespace Rok.PresentationTests.ViewModels.Playlist;

public class PlaylistViewModelTests
{
    private sealed class RecordingNavigationService() : NavigationService(Mock.Of<ITelemetryClient>())
    {
        public List<long?> EditedPlaylists { get; } = [];

        public override void NavigateToSmartPlaylistEditor(long? playlistId) => EditedPlaylists.Add(playlistId);
    }

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static PlaylistViewModel Build(NavigationService navigation) => new(
        Mock.Of<IBackdropLoader>(),
        navigation,
        Mock.Of<IPlayerService>(),
        Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>(),
        Placeholder<PlaylistDataLoader>(),
        Placeholder<PlaylistPictureService>(),
        Placeholder<PlaylistUpdateService>(),
        Placeholder<PlaylistGenerationService>(),
        Placeholder<PlaylistExportService>(),
        NullLogger<PlaylistViewModel>.Instance);

    [Fact(DisplayName = "edit_rules_command_navigates_to_editor")]
    public void EditRulesCommand_NavigatesToEditorWithPlaylistId()
    {
        RecordingNavigationService navigation = new();
        PlaylistViewModel sut = Build(navigation);
        sut.SetData(new PlaylistHeaderDto { Id = 17 });

        sut.EditRulesCommand.Execute(null);

        Assert.Equal<long?>(17, Assert.Single(navigation.EditedPlaylists));
    }

    private sealed class OrderHarness
    {
        private readonly FakeMediator _mediator = new();
        private readonly Mock<IPlayerService> _player = new();
        private readonly List<List<long>> _played = [];

        public OrderHarness(bool saveSucceeds = true)
        {
            Mock<ITrackViewModelFactory> factory = new();
            factory.Setup(f => f.Create()).Returns(() => Placeholder<TrackViewModel>());
            _mediator.Setup<GetTracksByPlaylistIdRequest, Result<IEnumerable<TrackDto>>>()
                .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto> { new() { Id = 1 }, new() { Id = 2 }, new() { Id = 3 } }));
            _mediator.Setup<MovePlaylistTracksRequest, Result<bool>>()
                .Returns(saveSucceeds ? Result<bool>.Ok(true) : Result<bool>.Fail(new OperationError("test.boom", "boom")));
            _player.Setup(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto?>()))
                .Callback<List<TrackDto>, TrackDto?>((tracks, _) => _played.Add(tracks.Select(t => t.Id).ToList()));

            PlaylistUpdateService updateService = new(_mediator, new Messenger(), Placeholder<PlaylistPictureService>(), NullLogger<PlaylistUpdateService>.Instance);
            Sut = new PlaylistViewModel(
                Mock.Of<IBackdropLoader>(),
                new NavigationService(Mock.Of<ITelemetryClient>()),
                _player.Object,
                Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>(),
                new PlaylistDataLoader(_mediator, factory.Object, NullLogger<PlaylistDataLoader>.Instance),
                Placeholder<PlaylistPictureService>(),
                updateService,
                Placeholder<PlaylistGenerationService>(),
                Placeholder<PlaylistExportService>(),
                NullLogger<PlaylistViewModel>.Instance);
            Sut.SetData(new PlaylistHeaderDto { Id = 5, Type = (int)PlaylistType.Classic });
        }

        public PlaylistViewModel Sut { get; }

        public long[] LastPlayed => _played[^1].ToArray();

        public async Task LoadAsync()
        {
            await Sut.ListenCommand.ExecuteAsync(null);
            _played.Clear();
        }

        public long[] DisplayedIds => Sut.Tracks.Select(t => t.Track.Id).ToArray();
    }

    [Fact(DisplayName = "when_a_track_is_dragged_then_play_uses_the_new_order")]
    public async Task MoveTrackCommand_ThenListen_PlaysTheNewOrder()
    {
        OrderHarness harness = new();
        await harness.LoadAsync();
        harness.Sut.Tracks.Move(0, 2);

        await harness.Sut.MoveTrackCommand.ExecuteAsync(null);
        await harness.Sut.ListenCommand.ExecuteAsync(null);

        Assert.Equal(new long[] { 2, 3, 1 }, harness.LastPlayed);
    }

    [Fact(DisplayName = "when_a_track_is_dragged_then_clearing_the_sort_keeps_the_new_order")]
    public async Task MoveTrackCommand_ThenSortCycle_ReturnsToTheNewOrder()
    {
        OrderHarness harness = new();
        await harness.LoadAsync();
        harness.Sut.Tracks.Move(0, 2);
        await harness.Sut.MoveTrackCommand.ExecuteAsync(null);

        harness.Sut.SortCommand.Execute("Duration");
        harness.Sut.SortCommand.Execute("Duration");
        harness.Sut.SortCommand.Execute("Duration");

        Assert.Null(harness.Sut.CurrentSortColumn);
        Assert.Equal(new long[] { 2, 3, 1 }, harness.DisplayedIds);
    }

    [Fact(DisplayName = "when_saving_the_new_order_fails_then_play_keeps_the_saved_order")]
    public async Task MoveTrackCommand_WhenSaveFails_PlayKeepsPersistedOrder()
    {
        OrderHarness harness = new(saveSucceeds: false);
        await harness.LoadAsync();
        harness.Sut.Tracks.Move(0, 2);

        await harness.Sut.MoveTrackCommand.ExecuteAsync(null);
        await harness.Sut.ListenCommand.ExecuteAsync(null);

        Assert.Equal(new long[] { 1, 2, 3 }, harness.LastPlayed);
    }

    [Fact(DisplayName = "when_the_order_is_shuffled_then_play_follows_the_displayed_order")]
    public async Task ShufflePlaylistCommand_ThenListen_PlaysTheDisplayedOrder()
    {
        OrderHarness harness = new();
        await harness.LoadAsync();
        long[] displayed = [1, 2, 3];

        for (int attempt = 0; attempt < 20 && displayed.SequenceEqual(new long[] { 1, 2, 3 }); attempt++)
        {
            harness.Sut.ShufflePlaylistCommand.Execute(null);
            displayed = harness.DisplayedIds;
        }

        await harness.Sut.ListenCommand.ExecuteAsync(null);

        Assert.Equal(displayed, harness.LastPlayed);
    }

    [Fact(DisplayName = "edit_rules_command_ignores_an_unsaved_playlist")]
    public void EditRulesCommand_WithoutId_DoesNothing()
    {
        RecordingNavigationService navigation = new();
        PlaylistViewModel sut = Build(navigation);

        sut.EditRulesCommand.Execute(null);

        Assert.Empty(navigation.EditedPlaylists);
    }
}