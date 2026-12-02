using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Messages;
using Rok.Services;
using Rok.Shared.Enums;

namespace Rok.PresentationTests.Services;

public class ArtistMergeNotifierTests
{
    private readonly IMessenger _messenger = new Messenger();
    private readonly List<(string Kind, long Id, ActionType Action)> _sent = [];

    public ArtistMergeNotifierTests()
    {
        _messenger.Subscribe<ArtistUpdateMessage>(m => _sent.Add(("artist", m.Id, m.Action)));
        _messenger.Subscribe<AlbumUpdateMessage>(m => _sent.Add(("album", m.Id, m.Action)));
        _messenger.Subscribe<PlaylistUpdatedMessage>(m => _sent.Add(("playlist", m.Id, m.Action)));
    }

    private static ArtistMergeOutcome Outcome(EArtistRenameState state)
        => new(state, 9, "Target", [], [], [4], 7, [21], [22, 23]);

    [Theory(DisplayName = "notifier_publishes_delete_update_album_and_playlist_messages")]
    [InlineData(EArtistRenameState.Completed)]
    [InlineData(EArtistRenameState.Partial)]
    public void Publish_CompletedOrPartial_SendsTheMergeMessages(EArtistRenameState state)
    {
        // Arrange
        ArtistMergeNotifier sut = new(_messenger);

        // Act
        bool published = sut.Publish(Outcome(state));

        // Assert
        Assert.True(published);
        Assert.Equal(
            [
                ("artist", 7L, ActionType.Delete),
                ("artist", 9L, ActionType.Update),
                ("album", 21L, ActionType.Delete),
                ("album", 22L, ActionType.Update),
                ("album", 23L, ActionType.Update),
                ("playlist", 4L, ActionType.Update)
            ],
            _sent);
    }

    [Fact(DisplayName = "notifier_sends_nothing_when_the_merge_was_blocked")]
    public void Publish_Blocked_SendsNothing()
    {
        // Arrange
        ArtistMergeNotifier sut = new(_messenger);

        // Act
        bool published = sut.Publish(Outcome(EArtistRenameState.Blocked));

        // Assert
        Assert.False(published);
        Assert.Empty(_sent);
    }
}