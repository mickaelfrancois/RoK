using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Messages;
using Rok.Services;
using Rok.ViewModels.Playlists.Services;

namespace Rok.PresentationTests.ViewModels.Playlists.Services;

public sealed class PlaylistCreationServiceTests : IDisposable
{
    private readonly FakeMediator _mediator = new();
    private readonly IMessenger _messenger = new Messenger();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly RecordingNavigationService _navigation = new();
    private readonly List<PlaylistUpdatedMessage> _messages = [];
    private readonly IDisposable _subscription;
    private readonly PlaylistCreationService _sut;

    private sealed class RecordingNavigationService() : NavigationService(Mock.Of<ITelemetryClient>())
    {
        public List<string> Calls { get; } = [];

        public override void NavigateToSmartPlaylistEditor(long? playlistId) => Calls.Add($"editor:{playlistId?.ToString() ?? "new"}");

        public override void NavigateToSmartPlaylist(long playlistId) => Calls.Add($"smart:{playlistId}");
    }

    public PlaylistCreationServiceTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _sut = new PlaylistCreationService(_mediator, _messenger, _navigation, _resources.Object, NullLogger<PlaylistCreationService>.Instance);
        _subscription = _messenger.Subscribe<PlaylistUpdatedMessage>(message => _messages.Add(message));
    }

    public void Dispose() => _subscription.Dispose();

    [Fact(DisplayName = "starting_a_smart_playlist_opens_the_editor_and_writes_nothing")]
    public void StartSmartPlaylistCreation_OpensEditorWithoutWriting()
    {
        _sut.StartSmartPlaylistCreation();

        Assert.Equal(["editor:new"], _navigation.Calls);
        Assert.Empty(_mediator.Sent<CreatePlaylistRequest>());
        Assert.Empty(_mediator.Sent<UpdatePlaylistRequest>());
        Assert.Empty(_messages);
    }
}