using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Application.Player.Mix;

namespace Rok.ApplicationTests.Player;

public class PlayerServiceQueueStateTests
{
    private static readonly RadioStationDto Station = new(Id: 0, Name: "N", StreamUrl: "http://s/", HomepageUrl: null, StationUuid: null, FaviconUrl: null, CountryCode: null, Codec: null, Bitrate: null, AddedAt: DateTime.UtcNow, LastListen: null);

    private static TrackDto Track(long id) => new() { Id = id, Title = $"T{id}", MusicFile = $"C:\\tmp{id}.mp3" };

    private static (PlayerService Service, Mock<IPlayerEngine> Engine, Messenger Messenger) CreateService(
        ISystemMediaTransportControlsService? smtc = null,
        IDiscordRichPresenceService? discord = null)
    {
        Mock<IPlayerEngine> engine = new();
        Mock<IAppOptions> appOptions = new();
        Messenger messenger = new();

        appOptions.SetupGet(o => o.CrossFade).Returns(false);
        engine.Setup(e => e.SetTrack(It.IsAny<TrackDto>(), It.IsAny<float>())).Returns(true);
        engine.Setup(e => e.SetStream(It.IsAny<RadioStationDto>())).Returns(true);

        PlayerService service = new(
            Mock.Of<ICallDetectionService>(),
            engine.Object,
            appOptions.Object,
            discord,
            smtc,
            Mock.Of<IAlbumPicture>(),
            TimeProvider.System,
            messenger,
            Mock.Of<IMixCueProvider>(),
            NullLogger<PlayerService>.Instance);

        return (service, engine, messenger);
    }

    [Fact(DisplayName = "when_tracks_are_added_after_radio_playback_mode_is_music_and_next_advances")]
    public void When_tracks_are_added_after_radio_playback_mode_is_music_and_next_advances()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine, _) = CreateService();
        TrackDto first = Track(1);
        TrackDto second = Track(2);
        service.PlayRadioStation(Station);

        // Act
        service.AddTracksToPlaylist([first, second]);
        service.Next();

        // Assert
        Assert.Equal(EPlaybackMode.Music, service.Mode);
        Assert.Null(service.CurrentStation);
        Assert.Same(second, service.CurrentTrack);
        engine.Verify(e => e.SetTrack(second, It.IsAny<float>()), Times.Once);
    }

    [Fact(DisplayName = "when_tracks_are_inserted_after_radio_playback_mode_is_music_and_next_advances")]
    public void When_tracks_are_inserted_after_radio_playback_mode_is_music_and_next_advances()
    {
        // Arrange
        (PlayerService service, _, _) = CreateService();
        TrackDto second = Track(2);
        service.PlayRadioStation(Station);

        // Act
        service.InsertTracksToPlaylist([Track(1), second]);
        service.Next();

        // Assert
        Assert.Equal(EPlaybackMode.Music, service.Mode);
        Assert.Same(second, service.CurrentTrack);
    }

    [Fact(DisplayName = "when_tracks_are_added_to_an_empty_fresh_player_mode_is_music")]
    public void When_tracks_are_added_to_an_empty_fresh_player_mode_is_music()
    {
        // Arrange
        (PlayerService service, _, _) = CreateService();

        // Act
        service.AddTracksToPlaylist([Track(1)]);

        // Assert
        Assert.Equal(EPlaybackMode.Music, service.Mode);
    }

    [Fact(DisplayName = "when_play_follows_stop_the_current_track_is_loaded_again")]
    public void When_play_follows_stop_the_current_track_is_loaded_again()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine, _) = CreateService();
        TrackDto first = Track(1);
        service.LoadPlaylist([first, Track(2)], first);
        service.Stop(true);

        // Act
        service.Play();

        // Assert
        engine.Verify(e => e.SetTrack(first, It.IsAny<float>()), Times.Exactly(2));
        Assert.Equal(EPlaybackState.Playing, service.PlaybackState);
    }

    [Fact(DisplayName = "when_play_follows_stop_on_an_empty_queue_nothing_is_played")]
    public void When_play_follows_stop_on_an_empty_queue_nothing_is_played()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine, _) = CreateService();
        service.PlayRadioStation(Station);
        service.Stop(true);
        engine.Invocations.Clear();

        // Act
        service.Play();

        // Assert
        engine.Verify(e => e.Play(), Times.Never);
        Assert.Equal(EPlaybackState.Stopped, service.PlaybackState);
    }

    [Fact(DisplayName = "when_next_is_pressed_on_the_last_track_playback_is_left_untouched")]
    public void When_next_is_pressed_on_the_last_track_playback_is_left_untouched()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine, _) = CreateService();
        TrackDto only = Track(1);
        service.LoadPlaylist([only], only);
        engine.Invocations.Clear();

        // Act
        service.Next();

        // Assert
        Assert.Equal(EPlaybackState.Playing, service.PlaybackState);
        engine.Verify(e => e.SetTrack(It.IsAny<TrackDto>(), It.IsAny<float>()), Times.Never);
    }

    [Fact(DisplayName = "when_previous_is_pressed_on_the_first_track_playback_is_left_untouched")]
    public void When_previous_is_pressed_on_the_first_track_playback_is_left_untouched()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine, _) = CreateService();
        TrackDto only = Track(1);
        engine.SetupGet(e => e.Position).Returns(0);
        service.LoadPlaylist([only], only);

        // Act
        service.Previous();

        // Assert
        Assert.Equal(EPlaybackState.Playing, service.PlaybackState);
    }

    [Fact(DisplayName = "when_the_last_track_ends_playback_state_becomes_stopped")]
    public void When_the_last_track_ends_playback_state_becomes_stopped()
    {
        // Arrange
        (PlayerService service, Mock<IPlayerEngine> engine, _) = CreateService();
        TrackDto only = Track(1);
        service.LoadPlaylist([only], only);

        // Act
        engine.Raise(e => e.OnMediaEnded += null, EventArgs.Empty);

        // Assert
        Assert.Equal(EPlaybackState.Stopped, service.PlaybackState);
    }

    [Fact(DisplayName = "when_next_follows_stop_mode_is_music_again")]
    public void When_next_follows_stop_mode_is_music_again()
    {
        // Arrange
        (PlayerService service, _, _) = CreateService();
        TrackDto first = Track(1);
        TrackDto second = Track(2);
        service.LoadPlaylist([first, second], first);
        service.Stop(true);

        // Act
        service.Next();

        // Assert
        Assert.Equal(EPlaybackMode.Music, service.Mode);
        Assert.Same(second, service.CurrentTrack);
    }

    [Fact(DisplayName = "when_radio_resumes_after_pause_smtc_and_discord_are_restored")]
    public void When_radio_resumes_after_pause_smtc_and_discord_are_restored()
    {
        // Arrange
        Mock<ISystemMediaTransportControlsService> smtc = new();
        Mock<IDiscordRichPresenceService> discord = new();
        (PlayerService service, _, _) = CreateService(smtc.Object, discord.Object);
        service.PlayRadioStation(Station);
        service.Pause();
        smtc.Invocations.Clear();
        discord.Invocations.Clear();

        // Act
        service.Play();

        // Assert
        smtc.Verify(s => s.UpdatePlaybackState(PlaybackStatus.Playing), Times.Once);
        discord.Verify(d => d.UpdateRadioStation(Station), Times.Once);
    }

    [Fact(DisplayName = "when_the_queue_changes_the_published_tracks_are_a_snapshot")]
    public void When_the_queue_changes_the_published_tracks_are_a_snapshot()
    {
        // Arrange
        (PlayerService service, _, Messenger messenger) = CreateService();
        List<TrackDto>? published = null;
        using IDisposable subscription = messenger.Subscribe<PlaylistChanged>(m => published = m.Tracks);
        service.LoadPlaylist([Track(1)], null);

        // Act
        service.AddTracksToPlaylist([Track(2)]);
        List<TrackDto> firstPublication = published!;
        service.AddTracksToPlaylist([Track(3)]);

        // Assert
        Assert.NotSame(service.Playlist, firstPublication);
        Assert.Equal(2, firstPublication.Count);
    }

    [Fact(DisplayName = "when_the_queue_is_read_while_it_changes_no_exception_is_thrown")]
    public async Task When_the_queue_is_read_while_it_changes_no_exception_is_thrown()
    {
        // Arrange
        (PlayerService service, _, _) = CreateService();
        service.LoadPlaylist([Track(1)], null);
        using CancellationTokenSource cts = new();

        Task writer = Task.Run(() =>
        {
            while (!cts.IsCancellationRequested)
            {
                service.AddTracksToPlaylist([Track(2), Track(3), Track(4), Track(5)]);
                service.ClearUpcoming();
            }
        });

        // Act
        Exception? failure = null;

        try
        {
            for (int i = 0; i < 20000; i++)
            {
                service.GetQueue();
                service.CountUpcomingByTrack(3);
            }
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        await cts.CancelAsync();
        await writer;

        // Assert
        Assert.Null(failure);
    }
}