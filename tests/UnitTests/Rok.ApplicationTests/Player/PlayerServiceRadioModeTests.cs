using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Player;
using Rok.Application.Player.Mix;

namespace Rok.ApplicationTests.Player;

public class PlayerServiceRadioModeTests
{
    private static (PlayerService Service, Mock<IPlayerEngine> Engine) CreateService()
    {
        Mock<IPlayerEngine> engine = new();
        Mock<IAppOptions> appOptions = new();
        Mock<ICallDetectionService> callDetection = new();
        Mock<IAlbumPicture> albumPicture = new();

        appOptions.SetupGet(o => o.CrossFade).Returns(false);

        PlayerService service = new(
            callDetection.Object,
            engine.Object,
            appOptions.Object,
            discordService: null,
            smtcService: null,
            albumPicture: albumPicture.Object,
            timeProvider: TimeProvider.System,
            messenger: new Messenger(),
            mixCues: Mock.Of<IMixCueProvider>(),
            logger: NullLogger<PlayerService>.Instance);

        return (service, engine);
    }

    [Fact(DisplayName = "PlayRadioStation should switch mode to Radio and clear the playlist")]
    public void PlayRadioStation_ShouldSwitchToRadio_AndClearPlaylist()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        service.LoadPlaylist([new TrackDto { Id = 1, Title = "T", MusicFile = "C:\\tmp.mp3" }], null);
        RadioStationDto station = new(Id: 0, Name: "Nova", StreamUrl: "http://stream/nova.mp3", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null);

        // Act
        service.PlayRadioStation(station);

        // Assert
        Assert.Equal(EPlaybackMode.Radio, service.Mode);
        Assert.Empty(service.Playlist);
        Assert.Null(service.CurrentTrack);
        Assert.Equal(station, service.CurrentStation);
        engine.Verify(e => e.SetStream(station), Times.Once);
    }

    [Fact(DisplayName = "Next should be a no-op when in radio mode")]
    public void Next_ShouldBeNoOp_WhenInRadioMode()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        service.PlayRadioStation(new RadioStationDto(Id: 0, Name: "N", StreamUrl: "http://s/", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null));

        // Act
        service.Next();

        // Assert
        Assert.Equal(EPlaybackMode.Radio, service.Mode);
        Assert.False(service.CanNext);
    }

    [Fact(DisplayName = "when_in_radio_mode_previous_does_not_restart_even_after_three_seconds")]
    public void Previous_ShouldBeNoOp_WhenInRadioModeAfterThreshold()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        engine.SetupGet(e => e.Position).Returns(10);
        service.PlayRadioStation(new RadioStationDto(Id: 0, Name: "N", StreamUrl: "http://s/", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null));

        // Act
        service.Previous();

        // Assert
        engine.Verify(e => e.SetPosition(It.IsAny<double>()), Times.Never);
        Assert.False(service.CanPrevious);
    }

    [Fact(DisplayName = "Starting music should stop active radio and switch mode to Music")]
    public void Start_ShouldStopRadio_AndSwitchToMusic()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        engine.Setup(e => e.SetTrack(It.IsAny<TrackDto>(), It.IsAny<float>())).Returns(true);
        service.PlayRadioStation(new RadioStationDto(Id: 0, Name: "N", StreamUrl: "http://s/", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null));

        // Act
        service.LoadPlaylist([new TrackDto { Id = 1, Title = "T", MusicFile = "C:\\tmp.mp3" }], null);
        service.Start();

        // Assert
        Assert.Equal(EPlaybackMode.Music, service.Mode);
        Assert.Null(service.CurrentStation);
    }

    [Fact(DisplayName = "Position setter should be a no-op when in radio mode")]
    public void Position_ShouldBeNoOp_WhenInRadioMode()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        service.PlayRadioStation(new RadioStationDto(Id: 0, Name: "N", StreamUrl: "http://s/", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null));

        // Act
        service.Position = 42;

        // Assert
        engine.Verify(e => e.SetPosition(It.IsAny<double>()), Times.Never);
    }

    private static RadioStationDto BuildStation(string name) => new(Id: 0, Name: name, StreamUrl: $"http://s/{name}", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null);

    private static bool WaitUntil(Func<bool> condition, int timeoutMilliseconds = 2000)
    {
        return SpinWait.SpinUntil(condition, timeoutMilliseconds);
    }

    [Fact(DisplayName = "when_the_radio_stream_ends_playback_is_stopped_and_the_station_cleared")]
    public void WhenRadioStreamEnds_PlaybackIsStoppedAndStationCleared()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        service.PlayRadioStation(BuildStation("N"));

        // Act
        engine.Raise(e => e.OnMediaEnded += null, engine.Object, EventArgs.Empty);
        bool stopped = WaitUntil(() => service.PlaybackState == EPlaybackState.Stopped);

        // Assert
        Assert.True(stopped);
        Assert.Null(service.CurrentStation);
        Assert.Equal(EPlaybackMode.None, service.Mode);
        engine.Verify(e => e.Stop(), Times.Once);
    }

    [Fact(DisplayName = "when_a_new_station_started_before_the_ended_stream_is_handled_nothing_is_stopped")]
    public void WhenNewStationStartedBeforeEndedStreamIsHandled_NothingIsStopped()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        RadioStationDto second = BuildStation("second");
        service.PlayRadioStation(BuildStation("first"));
        Lock transitionLock = (Lock)typeof(PlayerService).GetField("_transitionLock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(service)!;

        // Act
        lock (transitionLock)
        {
            engine.Raise(e => e.OnMediaEnded += null, engine.Object, EventArgs.Empty);
            service.PlayRadioStation(second);
        }

        Thread.Sleep(300);

        // Assert
        Assert.Equal(EPlaybackMode.Radio, service.Mode);
        Assert.Equal(second, service.CurrentStation);
        Assert.Equal(EPlaybackState.Playing, service.PlaybackState);
        engine.Verify(e => e.Stop(), Times.Once);
    }

    [Fact(DisplayName = "when_a_load_completes_after_a_radio_station_started_the_mode_stays_radio")]
    public void WhenLoadCompletesAfterRadioStationStarted_ModeStaysRadio()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        RadioStationDto station = BuildStation("N");
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        engine.Setup(e => e.SetTrack(It.IsAny<TrackDto>(), It.IsAny<float>()))
            .Callback<TrackDto, float>((_, _) => service.PlayRadioStation(station))
            .Returns(true);

        // Act
        service.LoadPlaylist([new TrackDto { Id = 1, Title = "T", MusicFile = "C:\\tmp.mp3" }], null);

        // Assert
        Assert.Equal(EPlaybackMode.Radio, service.Mode);
        Assert.Equal(station, service.CurrentStation);
        Assert.Null(service.CurrentTrack);
    }

    [Fact(DisplayName = "when_every_track_added_on_an_empty_queue_is_unreadable_radio_mode_is_left_and_playback_stopped")]
    public void WhenEveryAddedTrackIsUnreadable_RadioModeIsLeftAndPlaybackStopped()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine) = CreateService();
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);
        engine.Setup(e => e.SetTrack(It.IsAny<TrackDto>(), It.IsAny<float>())).Returns(false);
        service.PlayRadioStation(BuildStation("N"));

        // Act
        service.AddTracksToPlaylist([new TrackDto { Id = 1, Title = "T", MusicFile = "C:\\tmp.mp3" }]);

        // Assert
        Assert.NotEqual(EPlaybackMode.Radio, service.Mode);
        Assert.Null(service.CurrentStation);
        Assert.Equal(EPlaybackState.Stopped, service.PlaybackState);
    }
}