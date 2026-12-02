using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Application.Player.Mix;

namespace Rok.ApplicationTests.Player;

public class PlayerServiceInterruptionTests
{
    private readonly Mock<IPlayerEngine> _engine = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly Mock<ISystemMediaTransportControlsService> _smtc = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Messenger _messenger = new();
    private readonly TaskCompletionSource<bool> _crossfade = new();

    public PlayerServiceInterruptionTests()
    {
        _engine.Setup(o => o.SetTrack(It.IsAny<TrackDto>(), It.IsAny<float>())).Returns(true);
        _engine.Setup(o => o.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        _engine.Setup(o => o.CrossfadeToAsync(It.IsAny<TrackDto>(), It.IsAny<float>(), It.IsAny<double>(), It.IsAny<CancellationToken>())).Returns(_crossfade.Task);
        _engine.SetupGet(o => o.Position).Returns(95);
        _engine.SetupGet(o => o.Length).Returns(100);
        _appOptions.SetupGet(o => o.CrossFade).Returns(true);
        _appOptions.SetupGet(o => o.CrossfadeDurationSeconds).Returns(5);
    }

    private PlayerService BuildService() => new(Mock.Of<ICallDetectionService>(), _engine.Object, _appOptions.Object, null, _smtc.Object, Mock.Of<IAlbumPicture>(), _time, _messenger, Mock.Of<IMixCueProvider>(), NullLogger<PlayerService>.Instance);

    private static List<TrackDto> BuildTracks(int count) => Enumerable.Range(1, count).Select(id => new TrackDto { Id = id, Title = $"t{id}" }).ToList();

    private static RadioStationDto BuildStation() => new(Id: 0, Name: "N", StreamUrl: "http://s/", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null);

    private void RaiseMediaAboutToEnd() => _engine.Raise(m => m.OnMediaAboutToEnd += null, EventArgs.Empty);

    [Fact(DisplayName = "loading_a_new_playlist_reports_the_duration_played_of_the_interrupted_track")]
    public void Loading_a_new_playlist_reports_the_duration_played_of_the_interrupted_track()
    {
        // Arrange
        double position = 0;
        _engine.SetupGet(o => o.Position).Returns(() => position);
        _engine.Setup(o => o.Stop()).Callback(() => position = 0);
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        position = 42;
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);
        List<TrackDto> newPlaylist = [new TrackDto { Id = 10, Title = "t10" }];

        // Act
        sut.LoadPlaylist(newPlaylist);

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Same(newPlaylist[0], message.NewTrack);
        Assert.Equal(1, message.PreviousTrack?.Id);
        Assert.Equal(42L, message.DurationPlayed);
    }

    [Fact(DisplayName = "reloading_a_playlist_on_the_same_track_reports_the_interrupted_listen")]
    public void Reloading_a_playlist_on_the_same_track_reports_the_interrupted_listen()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.LoadPlaylist(BuildTracks(3));

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Equal(1, message.NewTrack?.Id);
        Assert.Equal(1, message.PreviousTrack?.Id);
        Assert.Equal(95L, message.DurationPlayed);
    }

    [Fact(DisplayName = "loading_a_new_playlist_publishes_a_single_media_changed_message")]
    public void Loading_a_new_playlist_publishes_a_single_media_changed_message()
    {
        // Arrange
        PlayerService sut = BuildService();
        List<TrackDto> tracks = BuildTracks(2);
        sut.LoadPlaylist(tracks);
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.LoadPlaylist(BuildTracks(3).Skip(2).ToList());

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Equal(3, message.NewTrack?.Id);
        Assert.Same(tracks[0], message.PreviousTrack);
    }

    [Fact(DisplayName = "stopping_the_playback_reports_the_duration_played_of_the_current_track")]
    public void Stopping_the_playback_reports_the_duration_played_of_the_current_track()
    {
        // Arrange
        double position = 0;
        _engine.SetupGet(o => o.Position).Returns(() => position);
        _engine.Setup(o => o.Stop()).Callback(() => position = 0);
        PlayerService sut = BuildService();
        List<TrackDto> tracks = BuildTracks(2);
        sut.LoadPlaylist(tracks);
        position = 42;
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.Stop(true);

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Null(message.NewTrack);
        Assert.Same(tracks[0], message.PreviousTrack);
        Assert.Equal(42L, message.DurationPlayed);
    }

    [Fact(DisplayName = "stopping_twice_reports_the_listen_only_once")]
    public void Stopping_twice_reports_the_listen_only_once()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.Stop(true);
        sut.Stop(true);

        // Assert
        Assert.Single(messages);
    }

    [Fact(DisplayName = "play_after_a_stop_announces_the_reloaded_track_without_reporting_a_second_listen")]
    public void Play_after_a_stop_announces_the_reloaded_track_without_reporting_a_second_listen()
    {
        // Arrange
        PlayerService sut = BuildService();
        List<TrackDto> tracks = BuildTracks(2);
        sut.LoadPlaylist(tracks);
        sut.Stop(true);
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.Play();

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Same(tracks[0], message.NewTrack);
        Assert.Null(message.PreviousTrack);
        Assert.Equal(EPlaybackState.Playing, sut.PlaybackState);
    }

    [Fact(DisplayName = "loading_a_playlist_after_a_stop_does_not_report_the_stopped_track_again")]
    public void Loading_a_playlist_after_a_stop_does_not_report_the_stopped_track_again()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        sut.Stop(true);
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.LoadPlaylist(BuildTracks(3).Skip(2).ToList());

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Equal(3, message.NewTrack?.Id);
        Assert.Null(message.PreviousTrack);
    }

    [Fact(DisplayName = "stopping_a_radio_does_not_report_a_listen")]
    public void Stopping_a_radio_does_not_report_a_listen()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.PlayRadioStation(BuildStation());
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.Stop(true);

        // Assert
        Assert.Empty(messages);
    }

    [Fact(DisplayName = "starting_a_radio_reports_the_duration_played_of_the_current_track")]
    public void Starting_a_radio_reports_the_duration_played_of_the_current_track()
    {
        // Arrange
        double position = 0;
        _engine.SetupGet(o => o.Position).Returns(() => position);
        _engine.Setup(o => o.Stop()).Callback(() => position = 0);
        _engine.Setup(o => o.SetStream(It.IsAny<RadioStationDto>())).Callback(() => position = 0).Returns(true);
        PlayerService sut = BuildService();
        List<TrackDto> tracks = BuildTracks(2);
        TrackDto first = tracks[0];
        sut.LoadPlaylist(tracks);
        position = 37;
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        sut.PlayRadioStation(BuildStation());

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.Null(message.NewTrack);
        Assert.Same(first, message.PreviousTrack);
        Assert.Equal(37L, message.DurationPlayed);
    }

    [Fact(DisplayName = "the_end_of_the_queue_reports_the_last_listen_once_and_keeps_the_last_track_current")]
    public void The_end_of_the_queue_reports_the_last_listen_once_and_keeps_the_last_track_current()
    {
        // Arrange
        PlayerService sut = BuildService();
        List<TrackDto> tracks = BuildTracks(1);
        sut.LoadPlaylist(tracks);
        _engine.SetupGet(m => m.Position).Returns(180);
        List<MediaChangedMessage> messages = [];
        using IDisposable subscription = _messenger.Subscribe<MediaChangedMessage>(messages.Add);

        // Act
        _engine.Raise(m => m.OnMediaEnded += null, EventArgs.Empty);
        sut.Stop(true);

        // Assert
        MediaChangedMessage message = Assert.Single(messages);
        Assert.True(message.QueueEnded);
        Assert.Null(message.NewTrack);
        Assert.Same(tracks[0], message.PreviousTrack);
        Assert.Equal(180, message.DurationPlayed);
        Assert.Same(tracks[0], sut.CurrentTrack);
    }

    [Fact(DisplayName = "starting_a_radio_during_a_crossfade_does_not_promote_the_incoming_track")]
    public void Starting_a_radio_during_a_crossfade_does_not_promote_the_incoming_track()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        RaiseMediaAboutToEnd();

        // Act
        sut.PlayRadioStation(BuildStation());
        _crossfade.SetResult(true);

        // Assert
        Assert.Equal(EPlaybackMode.Radio, sut.Mode);
        Assert.Null(sut.CurrentTrack);
    }

    [Fact(DisplayName = "starting_a_track_during_a_pending_crossfade_keeps_the_chosen_track")]
    public void Starting_a_track_during_a_pending_crossfade_keeps_the_chosen_track()
    {
        // Arrange
        PlayerService sut = BuildService();
        List<TrackDto> tracks = BuildTracks(3);
        sut.LoadPlaylist(tracks);
        RaiseMediaAboutToEnd();

        // Act
        sut.Start(tracks[2]);
        _crossfade.SetResult(true);

        // Assert
        Assert.Equal(3, sut.CurrentTrack?.Id);
    }

    [Fact(DisplayName = "pausing_during_a_pending_crossfade_rearms_the_end_of_track_notification")]
    public void Pausing_during_a_pending_crossfade_rearms_the_end_of_track_notification()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        RaiseMediaAboutToEnd();
        _engine.Invocations.Clear();

        // Act
        sut.Pause();

        // Assert
        _engine.Verify(o => o.ClearNextTrack(), Times.Once);
    }

    [Fact(DisplayName = "pausing_with_a_gapless_track_queued_keeps_the_queued_track")]
    public void Pausing_with_a_gapless_track_queued_keeps_the_queued_track()
    {
        // Arrange
        _engine.Setup(o => o.QueueNextTrack(It.IsAny<TrackDto>(), It.IsAny<float>())).Returns(true);
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(2));
        sut.IsMuted = true;
        RaiseMediaAboutToEnd();
        _engine.Invocations.Clear();

        // Act
        sut.Pause();

        // Assert
        _engine.Verify(o => o.ClearNextTrack(), Times.Never);
    }

    [Fact(DisplayName = "play_after_the_queue_ended_reloads_the_current_track")]
    public void Play_after_the_queue_ended_reloads_the_current_track()
    {
        // Arrange
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(1));
        _engine.Raise(m => m.OnMediaEnded += null, EventArgs.Empty);

        // Act
        sut.Play();

        // Assert
        _engine.Verify(o => o.SetTrack(It.Is<TrackDto>(t => t.Id == 1), It.IsAny<float>()), Times.Exactly(2));
        Assert.Equal(EPlaybackState.Playing, sut.PlaybackState);
    }

    [Fact(DisplayName = "a_failing_smtc_timeline_update_does_not_escape_the_timer_callback")]
    public void A_failing_smtc_timeline_update_does_not_escape_the_timer_callback()
    {
        // Arrange
        _smtc.Setup(s => s.UpdateTimeline(It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).Throws(new InvalidOperationException("boom"));
        PlayerService sut = BuildService();
        sut.LoadPlaylist(BuildTracks(1));

        // Act
        Exception? exception = Record.Exception(() => _time.Advance(TimeSpan.FromSeconds(1)));

        // Assert
        Assert.Null(exception);
        _smtc.Verify(s => s.UpdateTimeline(It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Once);
    }
}