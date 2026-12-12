using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Scrobbling;

public class ScrobbleCoordinatorTests
{
    private readonly ScrobbleTestSupport _support = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IScrobbleQueueFlusher> _flusher = new();

    public ScrobbleCoordinatorTests()
    {
        _player.SetupGet(p => p.PlaybackState).Returns(EPlaybackState.Playing);
    }

    private ScrobbleCoordinator BuildSut() =>
        new(_support.Messenger, _player.Object, _support.Queue.Object, _support.Clients, _support.BuildAccounts(), _flusher.Object, _support.Time, NullLogger<ScrobbleCoordinator>.Instance);

    private static TrackDto Track(long id, long duration = 200) => new()
    {
        Id = id,
        Title = $"Song {id}",
        ArtistName = "Artist",
        AlbumName = "Album",
        TrackNumber = 3,
        Duration = duration,
    };

    [Fact(DisplayName = "eligible_listen_is_queued_for_each_connected_service")]
    public async Task MediaChanged_EligibleListen_QueuesOneRowPerService()
    {
        // Arrange
        using ScrobbleCoordinator sut = BuildSut();
        long startedAt = ScrobbleTestSupport.Start.ToUnixTimeSeconds();
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));
        _support.Time.Advance(TimeSpan.FromSeconds(120));

        // Act
        _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 120));
        await sut.DrainAsync();

        // Assert
        _support.Queue.Verify(q => q.AddAsync(It.Is<ScrobbleEntry>(e => e.Service == EScrobbleService.ListenBrainz && e.StartedAtUnix == startedAt && e.Title == "Song 1" && e.TrackNumber == 3), It.IsAny<CancellationToken>()), Times.Once);
        _flusher.Verify(f => f.RequestFlush(), Times.Once);
    }

    [Fact(DisplayName = "listen_below_the_threshold_is_not_queued")]
    public async Task MediaChanged_NonEligibleListen_QueuesNothing()
    {
        // Arrange
        using ScrobbleCoordinator sut = BuildSut();
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));

        // Act
        _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 10));
        await sut.DrainAsync();

        // Assert
        _support.Queue.Verify(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        _flusher.Verify(f => f.RequestFlush(), Times.Never);
    }

    [Fact(DisplayName = "queue_ended_reports_the_last_listen_once")]
    public async Task MediaChanged_QueueEnded_ReportsListenAndForgetsTrack()
    {
        // Arrange
        using ScrobbleCoordinator sut = BuildSut();
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));

        // Act
        _support.Messenger.Send(new MediaChangedMessage(Track(1), Track(1), 190) { QueueEnded = true });
        _support.Messenger.Send(new MediaChangedMessage(null, Track(1), 190));
        await sut.DrainAsync();

        // Assert
        _support.Queue.Verify(q => q.AddAsync(It.Is<ScrobbleEntry>(e => e.Service == EScrobbleService.ListenBrainz), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "disabled_service_gets_nothing")]
    public async Task MediaChanged_DisabledService_IsSkipped()
    {
        // Arrange
        _support.Options.Object.ListenBrainzScrobblingEnabled = false;
        using ScrobbleCoordinator sut = BuildSut();
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));

        // Act
        _support.Messenger.Send(new MediaStateChanged(EPlaybackState.Playing));
        _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 150));
        await sut.DrainAsync();

        // Assert
        _support.Queue.Verify(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.ListenBrainz.Verify(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "credentialless_service_gets_nothing")]
    public async Task MediaChanged_DisconnectedService_IsSkipped()
    {
        // Arrange
        _support.Credentials.Setup(c => c.Get(EScrobbleService.ListenBrainz)).Returns((string?)null);
        using ScrobbleCoordinator sut = BuildSut();
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));

        // Act
        _support.Messenger.Send(new MediaStateChanged(EPlaybackState.Playing));
        _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 150));
        await sut.DrainAsync();

        // Assert
        _support.Queue.Verify(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.ListenBrainz.Verify(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "now_playing_is_sent_once_at_the_first_playing_state")]
    public async Task MediaStateChanged_Playing_SendsNowPlayingOnce()
    {
        // Arrange
        _player.SetupGet(p => p.PlaybackState).Returns(EPlaybackState.Paused);
        using ScrobbleCoordinator sut = BuildSut();
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));

        // Act
        _support.Messenger.Send(new MediaStateChanged(EPlaybackState.Playing));
        _support.Messenger.Send(new MediaStateChanged(EPlaybackState.Playing));
        await sut.DrainAsync();

        // Assert
        _support.ListenBrainz.Verify(c => c.UpdateNowPlayingAsync(It.Is<ScrobbleTrack>(t => t.Title == "Song 1" && t.Album == "Album"), It.IsAny<CancellationToken>()), Times.Once);
        _support.Queue.Verify(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "now_playing_is_sent_at_once_when_the_track_starts_playing")]
    public async Task MediaChanged_WhilePlaying_SendsNowPlayingWithoutStateMessage()
    {
        // Arrange
        using ScrobbleCoordinator sut = BuildSut();

        // Act
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));
        _support.Messenger.Send(new MediaStateChanged(EPlaybackState.Playing));
        await sut.DrainAsync();

        // Assert
        _support.ListenBrainz.Verify(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "failing_client_does_not_break_the_loop")]
    public async Task HandleWork_ClientThrows_ListenStillQueued()
    {
        // Arrange
        _support.ListenBrainz.Setup(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));
        using ScrobbleCoordinator sut = BuildSut();

        // Act
        Exception? sendFailure = Record.Exception(() =>
        {
            _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));
            _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 150));
        });
        await sut.DrainAsync();

        // Assert
        Assert.Null(sendFailure);
        _support.ListenBrainz.Verify(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        _support.Queue.Verify(q => q.AddAsync(It.Is<ScrobbleEntry>(e => e.Service == EScrobbleService.ListenBrainz), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "send_returns_at_once_when_a_client_never_answers")]
    public void Send_ClientNeverAnswers_ReturnsImmediately()
    {
        // Arrange
        var never = new TaskCompletionSource();
        _support.ListenBrainz.Setup(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>())).Returns(never.Task);
        using ScrobbleCoordinator sut = BuildSut();
        sut.Start();

        // Act
        Exception? failure = Record.Exception(() =>
        {
            _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));
            _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 150));
        });

        // Assert
        Assert.Null(failure);
    }

    [Fact(DisplayName = "dispose_releases_the_subscriptions")]
    public async Task Dispose_ReleasesSubscriptions()
    {
        // Arrange
        ScrobbleCoordinator sut = BuildSut();
        sut.Start();
        sut.Dispose();

        // Act
        _support.Messenger.Send(new MediaChangedMessage(Track(1), null, null));
        _support.Messenger.Send(new MediaChangedMessage(Track(2), Track(1), 150));
        await sut.DrainAsync();

        // Assert
        _support.Queue.Verify(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.ListenBrainz.Verify(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}