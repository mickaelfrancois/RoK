using System.Runtime.CompilerServices;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Playlist;
using Rok.ViewModels.Playlist.Services;
using Rok.ViewModels.Playlists.Handlers;
using Rok.ViewModels.Playlists.Interfaces;
using Rok.ViewModels.Playlists.Services;
using Rok.ViewModels.Track;

namespace Rok.PresentationTests.ViewModels.Playlist.Services;

public class PlaylistUpdateServiceTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IArtistPicture> _artistPicture = new();

    private readonly IMessenger _messenger = new Messenger();

    private PlaylistUpdateService BuildService()
    {
        PlaylistPictureService pictureService = new(_artistPicture.Object, NullLogger<PlaylistPictureService>.Instance);
        return new PlaylistUpdateService(_mediator, _messenger, pictureService, Mock.Of<IStringResourceProvider>(), NullLogger<PlaylistUpdateService>.Instance);
    }

    private static PlaylistViewModel BuildPlaylistViewModel() => new(
        Mock.Of<IBackdropLoader>(),
        Placeholder<NavigationService>(),
        Mock.Of<IPlayerService>(),
        Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>(),
        Placeholder<PlaylistDataLoader>(),
        Placeholder<PlaylistPictureService>(),
        Placeholder<PlaylistUpdateService>(),
        Placeholder<PlaylistGenerationService>(),
        Placeholder<PlaylistExportService>(),
        NullLogger<PlaylistViewModel>.Instance);

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    [Fact(DisplayName = "SavePlaylistAsync should not call mediator when nothing has changed and forceUpdate is false")]
    public async Task SavePlaylistAsync_ShouldSkip_WhenNoChange()
    {
        // Arrange — persisted state mirrors the current playlist in every compared field
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix", Picture = null!, Duration = 0, TrackCount = 0, TrackMaximum = 0, DurationMaximum = 0 };
        PlaylistHeaderDto persisted = new() { Id = 1, Name = "Mix", Picture = string.Empty, Duration = 0, TrackCount = 0, TrackMaximum = 0, DurationMaximum = 0 };
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Ok(persisted));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: false);

        // Assert
        Assert.False(result);
        Assert.Empty(_mediator.Sent<UpdatePlaylistRequest>());
    }

    [Fact(DisplayName = "SavePlaylistAsync should call mediator when forceUpdate is true even without changes")]
    public async Task SavePlaylistAsync_ShouldUpdate_WhenForced()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix" };
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: true);

        // Assert
        Assert.True(result);
        UpdatePlaylistRequest sent = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal(1, sent.Id);
    }

    [Fact(DisplayName = "SavePlaylistAsync should carry ShuffleOnPlay into the update request and persist it on the playlist")]
    public async Task SavePlaylistAsync_ShouldCarryShuffleOnPlay_IntoRequestAndPlaylist()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix", ShuffleOnPlay = true };
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: true);

        // Assert
        UpdatePlaylistRequest sent = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.True(sent.ShuffleOnPlay);
        Assert.True(playlist.ShuffleOnPlay);
    }

    [Fact(DisplayName = "SavePlaylistAsync should carry RefreshOnPlay into the update request and persist it on the playlist")]
    public async Task SavePlaylistAsync_ShouldCarryRefreshOnPlay_IntoRequestAndPlaylist()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix", RefreshOnPlay = true };
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: true);

        // Assert
        UpdatePlaylistRequest sent = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.True(sent.RefreshOnPlay);
        Assert.True(playlist.RefreshOnPlay);
    }

    [Fact(DisplayName = "SavePlaylistAsync should reread persisted state and write when only a toggle changed")]
    public async Task SavePlaylistAsync_ShouldRereadAndWrite_WhenOnlyToggleChanged()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix", Picture = string.Empty, RefreshOnPlay = true };
        PlaylistHeaderDto persisted = new() { Id = 1, Name = "Mix", Picture = string.Empty, RefreshOnPlay = false };
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Ok(persisted));
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: false);

        // Assert
        Assert.True(result);
        UpdatePlaylistRequest sent = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.True(sent.RefreshOnPlay);
    }

    [Fact(DisplayName = "SavePlaylistAsync should write when the reread of the persisted state fails")]
    public async Task SavePlaylistAsync_ShouldWrite_WhenRereadFails()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix" };
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Fail(new OperationError("playlist.not_found", "not found")));
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: false);

        // Assert
        Assert.True(result);
        Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
    }

    [Fact(DisplayName = "SavePlaylistAsync should not reread persisted state when forceUpdate is true")]
    public async Task SavePlaylistAsync_ShouldNotReread_WhenForced()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix" };
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: true);

        // Assert
        Assert.True(result);
        Assert.Empty(_mediator.Sent<GetPlaylistByIdRequest>());
    }

    [Fact(DisplayName = "SavePlaylistAsync should return false when the mediator returns an error")]
    public async Task SavePlaylistAsync_ShouldReturnFalse_WhenMediatorFails()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix" };
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Fail(new OperationError("test.boom", "boom")));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SavePlaylistAsync(playlist, Array.Empty<TrackViewModel>(), forceUpdate: true);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "RemoveTrackAsync should return true when the mediator succeeds")]
    public async Task RemoveTrackAsync_ShouldReturnTrue_WhenSuccess()
    {
        // Arrange
        _mediator.Setup<RemoveTrackFromPlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.RemoveTrackAsync(playlistId: 1, trackId: 10);

        // Assert
        Assert.True(result);
        RemoveTrackFromPlaylistRequest sent = Assert.Single(_mediator.Sent<RemoveTrackFromPlaylistRequest>());
        Assert.Equal(1, sent.PlaylistId);
        Assert.Equal(10, sent.TrackId);
    }

    [Fact(DisplayName = "RemoveTrackAsync should return false when the mediator fails")]
    public async Task RemoveTrackAsync_ShouldReturnFalse_WhenFailure()
    {
        // Arrange
        _mediator.Setup<RemoveTrackFromPlaylistRequest, Result>().Returns(Result.Fail(new OperationError("test.boom", "boom")));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.RemoveTrackAsync(playlistId: 1, trackId: 10);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "DeletePlaylistAsync should return true when the mediator succeeds")]
    public async Task DeletePlaylistAsync_ShouldReturnTrue_WhenSuccess()
    {
        // Arrange
        _mediator.Setup<DeletePlaylistRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.DeletePlaylistAsync(playlistId: 1, playlistName: "Mix");

        // Assert
        Assert.True(result);
        DeletePlaylistRequest sent = Assert.Single(_mediator.Sent<DeletePlaylistRequest>());
        Assert.Equal(1, sent.Id);
    }

    [Fact(DisplayName = "DeletePlaylistAsync should return false when the mediator fails")]
    public async Task DeletePlaylistAsync_ShouldReturnFalse_WhenFailure()
    {
        // Arrange
        _mediator.Setup<DeletePlaylistRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.DeletePlaylistAsync(playlistId: 1, playlistName: "Mix");

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "SaveTracksPositionAsync should return true when the mediator succeeds")]
    public async Task SaveTracksPositionAsync_ShouldReturnTrue_WhenSuccess()
    {
        // Arrange
        _mediator.Setup<MovePlaylistTracksRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SaveTracksPositionAsync(playlistId: 1, new List<long> { 10, 20 });

        // Assert
        Assert.True(result);
        MovePlaylistTracksRequest sent = Assert.Single(_mediator.Sent<MovePlaylistTracksRequest>());
        Assert.Equal(1, sent.PlaylistId);
        Assert.True(sent.Tracks.SequenceEqual(new long[] { 10, 20 }));
    }

    [Fact(DisplayName = "when_tracks_are_reordered_then_an_update_message_is_sent")]
    public async Task SaveTracksPositionAsync_SendsUpdateMessage_WhenSuccess()
    {
        // Arrange
        _mediator.Setup<MovePlaylistTracksRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        List<PlaylistUpdatedMessage> messages = [];
        _messenger.Subscribe<PlaylistUpdatedMessage>(messages.Add);
        PlaylistUpdateService sut = BuildService();

        // Act
        await sut.SaveTracksPositionAsync(playlistId: 4, new List<long> { 10, 20 });

        // Assert
        PlaylistUpdatedMessage message = Assert.Single(messages);
        Assert.Equal(4, message.Id);
        Assert.Equal(ActionType.Update, message.Action);
    }

    [Fact(DisplayName = "when_tracks_are_reordered_then_the_playlist_stays_in_the_playlists_list")]
    public async Task SaveTracksPositionAsync_KeepsPlaylistInList_WhenHandledByPlaylistsHandler()
    {
        // Arrange
        PlaylistHeaderDto header = new() { Id = 4, Name = "Mix", Type = (int)PlaylistType.Classic };
        Mock<IPlaylistViewModelFactory> factory = new();
        factory.Setup(f => f.Create()).Returns(BuildPlaylistViewModel);
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Ok(header));
        _mediator.Setup<MovePlaylistTracksRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        PlaylistsDataLoader loader = new(_mediator, factory.Object, NullLogger<PlaylistsDataLoader>.Instance);
        loader.AddPlaylist(header);
        PlaylistUpdateMessageHandler handler = new(loader, NullLogger<PlaylistUpdateMessageHandler>.Instance);
        PlaylistUpdatedMessage? message = null;
        _messenger.Subscribe<PlaylistUpdatedMessage>(m => message = m);
        PlaylistUpdateService sut = BuildService();

        // Act
        await sut.SaveTracksPositionAsync(playlistId: 4, new List<long> { 10, 20 });
        await handler.HandleAsync(message!);

        // Assert
        Assert.Contains(loader.ViewModels, p => p.Playlist.Id == 4);
    }

    [Fact(DisplayName = "SaveTracksPositionAsync should return false when the mediator fails")]
    public async Task SaveTracksPositionAsync_ShouldReturnFalse_WhenFailure()
    {
        // Arrange
        _mediator.Setup<MovePlaylistTracksRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        PlaylistUpdateService sut = BuildService();

        // Act
        bool result = await sut.SaveTracksPositionAsync(playlistId: 1, new List<long> { 10 });

        // Assert
        Assert.False(result);
    }
}