using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Messages;
using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor.Services;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public sealed class SmartPlaylistEditorServiceTests : IDisposable
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlaylistService> _generator = new();
    private readonly IMessenger _messenger = new Messenger();
    private readonly List<PlaylistUpdatedMessage> _messages = [];
    private readonly IDisposable _subscription;
    private readonly SmartPlaylistEditorService _sut;

    public SmartPlaylistEditorServiceTests()
    {
        _sut = new SmartPlaylistEditorService(_mediator, _generator.Object, _messenger, NullLogger<SmartPlaylistEditorService>.Instance);
        _subscription = _messenger.Subscribe<PlaylistUpdatedMessage>(message => _messages.Add(message));
    }

    public void Dispose() => _subscription.Dispose();

    private static PlaylistHeaderDto Persisted() => new()
    {
        Id = 9,
        Name = "Old",
        Type = (int)PlaylistType.Smart,
        TrackMaximum = 100,
        DurationMaximum = 120,
        TrackCount = 12,
        Duration = 3600,
        Picture = "artist",
        ShuffleOnPlay = true,
        RefreshOnPlay = false
    };

    [Fact(DisplayName = "load_returns_the_playlist_when_found")]
    public async Task LoadAsync_WhenFound_ReturnsPlaylist()
    {
        PlaylistHeaderDto playlist = Persisted();
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Ok(playlist));

        PlaylistHeaderDto? result = await _sut.LoadAsync(9);

        Assert.Same(playlist, result);
        Assert.Equal(9, Assert.Single(_mediator.Sent<GetPlaylistByIdRequest>()).Id);
    }

    [Fact(DisplayName = "load_returns_null_when_the_request_fails")]
    public async Task LoadAsync_WhenFailed_ReturnsNull()
    {
        _mediator.Setup<GetPlaylistByIdRequest, Result<PlaylistHeaderDto>>().Returns(Result<PlaylistHeaderDto>.Fail(NotFoundError.ForEntity("Playlist", 9)));

        Assert.Null(await _sut.LoadAsync(9));
    }

    [Fact(DisplayName = "count_sums_the_groups_one_after_the_other")]
    public async Task CountAsync_SumsEachGroup()
    {
        _mediator.Setup<CountPlaylistTracksRequest, int>().Returns(4);

        int total = await _sut.CountAsync([new PlaylistGroupDto(), new PlaylistGroupDto()]);

        Assert.Equal(8, total);
        Assert.Equal(2, _mediator.Sent<CountPlaylistTracksRequest>().Count);
    }

    [Fact(DisplayName = "preview_returns_the_generated_tracks")]
    public async Task GeneratePreviewAsync_ReturnsGeneratedTracks()
    {
        _generator.Setup(g => g.GenerateAsync(It.IsAny<PlaylistHeaderDto>()))
            .ReturnsAsync(new PlaylistTracksDto { Tracks = [new TrackDto { Id = 1 }, new TrackDto { Id = 2 }] });

        List<TrackDto> tracks = await _sut.GeneratePreviewAsync(new PlaylistHeaderDto());

        Assert.Equal(2, tracks.Count);
    }

    [Fact(DisplayName = "create_stores_tracks_in_order_and_notifies")]
    public async Task CreateAsync_StoresTracksAndNotifies()
    {
        _mediator.Setup<CreatePlaylistRequest, Result<long>>().Returns(Result<long>.Ok(31));
        _mediator.Setup<CreatePlaylistTracksRequest, Unit>().Returns(Unit.Value);

        long? id = await _sut.CreateAsync(
            new PlaylistHeaderDto { Name = "New", TrackMaximum = 20, RefreshOnPlay = true, Groups = [new PlaylistGroupDto { Name = "g" }] },
            [new TrackDto { Id = 5 }, new TrackDto { Id = 6 }]);

        Assert.Equal(31, id);
        CreatePlaylistRequest created = Assert.Single(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Equal("New", created.Name);
        Assert.Equal(20, created.TrackMaximum);
        Assert.True(created.RefreshOnPlay);
        Assert.False(created.ShuffleOnPlay);
        Assert.Equal((int)PlaylistType.Smart, created.Type);
        Assert.Equal([5L, 6L], Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>()).Tracks.Select(t => t.TrackId));
        Assert.Equal(ActionType.Add, Assert.Single(_messages).Action);
    }

    [Fact(DisplayName = "create_without_tracks_does_not_touch_playlist_tracks")]
    public async Task CreateAsync_WithoutTracks_SendsNoTrackRequest()
    {
        _mediator.Setup<CreatePlaylistRequest, Result<long>>().Returns(Result<long>.Ok(31));

        await _sut.CreateAsync(new PlaylistHeaderDto { Name = "New" }, []);

        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
    }

    [Fact(DisplayName = "create_failure_returns_null_and_stays_silent")]
    public async Task CreateAsync_WhenFailed_ReturnsNull()
    {
        _mediator.Setup<CreatePlaylistRequest, Result<long>>().Returns(Result<long>.Fail(new OperationError("playlist.create_failed", "no")));

        long? id = await _sut.CreateAsync(new PlaylistHeaderDto { Name = "New" }, [new TrackDto { Id = 1 }]);

        Assert.Null(id);
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Empty(_messages);
    }

    [Fact(DisplayName = "save_keeps_statistics_picture_type_and_shuffle_of_the_stored_playlist")]
    public async Task SaveAsync_KeepsStoredFields()
    {
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        PlaylistGroupDto group = new() { Name = "g" };

        bool saved = await _sut.SaveAsync(
            Persisted(),
            new PlaylistHeaderDto { Name = "Renamed", TrackMaximum = 30, RefreshOnPlay = true, Groups = [group] },
            null);

        Assert.True(saved);
        UpdatePlaylistRequest update = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal(9, update.Id);
        Assert.Equal("Renamed", update.Name);
        Assert.Equal(30, update.TrackMaximum);
        Assert.True(update.RefreshOnPlay);
        Assert.Equal(12, update.TrackCount);
        Assert.Equal(3600, update.Duration);
        Assert.Equal("artist", update.Picture);
        Assert.Equal(120, update.DurationMaximum);
        Assert.True(update.ShuffleOnPlay);
        Assert.Equal((int)PlaylistType.Smart, update.Type);
        Assert.Same(group, Assert.Single(update.Groups));
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Equal(ActionType.Update, Assert.Single(_messages).Action);
    }

    [Fact(DisplayName = "save_replaces_the_tracks_when_new_ones_are_given")]
    public async Task SaveAsync_WithTracks_ReplacesTracks()
    {
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        _mediator.Setup<CreatePlaylistTracksRequest, Unit>().Returns(Unit.Value);

        await _sut.SaveAsync(Persisted(), new PlaylistHeaderDto { Name = "x" }, [new TrackDto { Id = 8 }]);

        CreatePlaylistTracksRequest tracks = Assert.Single(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Equal(9, tracks.PlaylistId);
        Assert.Equal(8, Assert.Single(tracks.Tracks).TrackId);
    }

    [Fact(DisplayName = "save_recomputes_the_statistics_from_the_new_tracks")]
    public async Task SaveAsync_WithTracks_RecomputesStatistics()
    {
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Ok());
        _mediator.Setup<CreatePlaylistTracksRequest, Unit>().Returns(Unit.Value);

        await _sut.SaveAsync(Persisted(), new PlaylistHeaderDto { Name = "x" }, [new TrackDto { Id = 8, Duration = 100 }, new TrackDto { Id = 9, Duration = 50 }]);

        UpdatePlaylistRequest update = Assert.Single(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Equal(2, update.TrackCount);
        Assert.Equal(150, update.Duration);
    }

    [Fact(DisplayName = "save_failure_returns_false_and_keeps_the_tracks")]
    public async Task SaveAsync_WhenFailed_ReturnsFalse()
    {
        _mediator.Setup<UpdatePlaylistRequest, Result>().Returns(Result.Fail(new OperationError("playlist.update_failed", "no")));

        bool saved = await _sut.SaveAsync(Persisted(), new PlaylistHeaderDto { Name = "x" }, [new TrackDto { Id = 8 }]);

        Assert.False(saved);
        Assert.Empty(_mediator.Sent<CreatePlaylistTracksRequest>());
        Assert.Empty(_messages);
    }
}