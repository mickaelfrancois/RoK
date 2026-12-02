using CleanArch.DevKit.Mediator.Results;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Player;
using Rok.Services.PlayerCommand;

namespace Rok.PresentationTests.Services.PlayerCommand;

public class PlayerCommandServiceTests
{
    private readonly Mock<IPlayerService> _player = new();
    private readonly FakeMediator _mediator = new();

    private PlayerCommandService BuildService() => new(_player.Object, _mediator);

    [Fact(DisplayName = "Play should delegate to the player service")]
    public void Play_ShouldDelegateToPlayer()
    {
        // Arrange
        PlayerCommandService sut = BuildService();

        // Act
        sut.Play();

        // Assert
        _player.Verify(p => p.Play(), Times.Once);
    }

    [Fact(DisplayName = "Pause should delegate to the player service")]
    public void Pause_ShouldDelegateToPlayer()
    {
        // Arrange
        PlayerCommandService sut = BuildService();

        // Act
        sut.Pause();

        // Assert
        _player.Verify(p => p.Pause(), Times.Once);
    }

    [Fact(DisplayName = "Next should delegate to player Skip")]
    public void Next_ShouldDelegateToPlayerSkip()
    {
        // Arrange
        PlayerCommandService sut = BuildService();

        // Act
        sut.Next();

        // Assert
        _player.Verify(p => p.Skip(), Times.Once);
    }

    [Fact(DisplayName = "Previous should delegate to player Previous")]
    public void Previous_ShouldDelegateToPlayer()
    {
        // Arrange
        PlayerCommandService sut = BuildService();

        // Act
        sut.Previous();

        // Assert
        _player.Verify(p => p.Previous(), Times.Once);
    }

    [Fact(DisplayName = "ToggleMute should invert the player IsMuted property")]
    public void ToggleMute_ShouldInvertIsMuted()
    {
        // Arrange
        _player.SetupProperty(p => p.IsMuted, false);
        PlayerCommandService sut = BuildService();

        // Act
        sut.ToggleMute();

        // Assert
        Assert.True(_player.Object.IsMuted);
    }

    [Theory(DisplayName = "CycleRepeatMode should move the player to the next repeat mode")]
    [InlineData(ERepeatMode.Off, ERepeatMode.All)]
    [InlineData(ERepeatMode.All, ERepeatMode.One)]
    [InlineData(ERepeatMode.One, ERepeatMode.Off)]
    public void CycleRepeatMode_ShouldApplyNextMode(ERepeatMode current, ERepeatMode expected)
    {
        // Arrange
        _player.SetupProperty(p => p.RepeatMode, current);
        PlayerCommandService sut = BuildService();

        // Act
        sut.CycleRepeatMode();

        // Assert
        Assert.Equal(expected, _player.Object.RepeatMode);
    }

    [Theory(DisplayName = "ToggleShuffle should flip the shuffle mode")]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ToggleShuffle_ShouldFlipShuffleMode(bool current, bool expected)
    {
        // Arrange
        _player.SetupProperty(p => p.IsShuffleEnabled, current);
        PlayerCommandService sut = BuildService();

        // Act
        sut.ToggleShuffle();

        // Assert
        Assert.Equal(expected, _player.Object.IsShuffleEnabled);
    }

    [Theory(DisplayName = "Toggle should pause when playing and play otherwise")]
    [InlineData(EPlaybackState.Playing, false, true)]
    [InlineData(EPlaybackState.Paused, true, false)]
    [InlineData(EPlaybackState.Stopped, true, false)]
    public void Toggle_ShouldRouteByPlaybackState(EPlaybackState state, bool expectPlay, bool expectPause)
    {
        // Arrange
        _player.SetupGet(p => p.PlaybackState).Returns(state);
        PlayerCommandService sut = BuildService();

        // Act
        sut.Toggle();

        // Assert
        _player.Verify(p => p.Play(), expectPlay ? Times.Once() : Times.Never());
        _player.Verify(p => p.Pause(), expectPause ? Times.Once() : Times.Never());
    }

    [Theory(DisplayName = "SetVolume should clamp the value between 0 and 100")]
    [InlineData(50d, 50d)]
    [InlineData(-10d, 0d)]
    [InlineData(150d, 100d)]
    public void SetVolume_ShouldClampToZeroToHundred(double input, double expected)
    {
        // Arrange
        _player.SetupProperty(p => p.Volume, 0d);
        PlayerCommandService sut = BuildService();

        // Act
        sut.SetVolume(input);

        // Assert
        Assert.Equal(expected, _player.Object.Volume);
    }

    [Fact(DisplayName = "ListenPlaylistAsync should return false when no playlist matches the name")]
    public async Task ListenPlaylistAsync_ShouldReturnFalse_WhenNoMatch()
    {
        // Arrange
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>()
                 .Returns(new List<PlaylistHeaderDto>());
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenPlaylistAsync("missing");

        // Assert
        Assert.False(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Never);
    }

    [Fact(DisplayName = "ListenPlaylistAsync should return false when matching playlist has no tracks")]
    public async Task ListenPlaylistAsync_ShouldReturnFalse_WhenNoTracks()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "MyMix" };
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>()
                 .Returns(new List<PlaylistHeaderDto> { playlist });
        _mediator.Setup<GetTracksByPlaylistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenPlaylistAsync("MyMix");

        // Assert
        Assert.False(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Never);
    }

    [Fact(DisplayName = "ListenPlaylistAsync should load and play tracks when playlist has tracks")]
    public async Task ListenPlaylistAsync_ShouldLoadAndPlay_WhenTracksExist()
    {
        // Arrange
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "MyMix" };
        List<TrackDto> tracks = new() { new TrackDto { Id = 10 } };
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>()
                 .Returns(new List<PlaylistHeaderDto> { playlist });
        _mediator.Setup<GetTracksByPlaylistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(tracks));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenPlaylistAsync("mymix");

        // Assert
        Assert.True(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Once);
        _player.Verify(p => p.Play(), Times.Once);
    }

    [Fact(DisplayName = "ListenAlbumAsync should return false when album does not exist")]
    public async Task ListenAlbumAsync_ShouldReturnFalse_WhenAlbumMissing()
    {
        // Arrange
        _mediator.Setup<GetAllAlbumsRequest, IEnumerable<AlbumDto>>()
                 .Returns(new List<AlbumDto>());
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenAlbumAsync("missing");

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "ListenAlbumAsync should load and play tracks when album exists")]
    public async Task ListenAlbumAsync_ShouldLoadAndPlay_WhenAlbumExists()
    {
        // Arrange
        AlbumDto album = new() { Id = 1, Name = "Best Of" };
        List<TrackDto> tracks = new() { new TrackDto { Id = 10 } };
        _mediator.Setup<GetAllAlbumsRequest, IEnumerable<AlbumDto>>()
                 .Returns(new List<AlbumDto> { album });
        _mediator.Setup<GetTracksByAlbumIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(tracks));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenAlbumAsync("Best Of");

        // Assert
        Assert.True(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Once);
        _player.Verify(p => p.Play(), Times.Once);
    }

    [Fact(DisplayName = "ListenArtistAsync should return false when artist does not exist")]
    public async Task ListenArtistAsync_ShouldReturnFalse_WhenArtistMissing()
    {
        // Arrange
        _mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>()
                 .Returns(new List<ArtistDto>());
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenArtistAsync("missing");

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "ListenArtistAsync should query tracks by the resolved artist id")]
    public async Task ListenArtistAsync_ShouldQueryTracksByArtistId()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Name = "Artist X" };
        List<TrackDto> tracks = new() { new TrackDto { Id = 10 } };
        _mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>()
                 .Returns(new List<ArtistDto> { artist });
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(tracks));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenArtistAsync("Artist X");

        // Assert
        Assert.True(result);
        GetTracksByArtistIdRequest sent = Assert.Single(_mediator.Sent<GetTracksByArtistIdRequest>());
        Assert.Equal(7, sent.ArtistId);
    }

    [Fact(DisplayName = "ListenGenreAsync should return false when genre does not exist")]
    public async Task ListenGenreAsync_ShouldReturnFalse_WhenGenreMissing()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>()
                 .Returns(new List<GenreDto>());
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenGenreAsync("missing");

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "ListenGenreAsync should query tracks by the resolved genre id")]
    public async Task ListenGenreAsync_ShouldQueryTracksByGenreId()
    {
        // Arrange
        GenreDto genre = new() { Id = 3, Name = "Rock" };
        List<TrackDto> tracks = new() { new TrackDto { Id = 10 } };
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>()
                 .Returns(new List<GenreDto> { genre });
        _mediator.Setup<GetTracksByGenreIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Ok(tracks));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenGenreAsync("Rock");

        // Assert
        Assert.True(result);
        GetTracksByGenreIdRequest sent = Assert.Single(_mediator.Sent<GetTracksByGenreIdRequest>());
        Assert.Equal(3, sent.GenreId);
    }

    [Fact(DisplayName = "when_the_album_track_request_fails_then_listen_album_returns_false")]
    public async Task ListenAlbumAsync_ShouldReturnFalse_WhenResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetAllAlbumsRequest, IEnumerable<AlbumDto>>()
                 .Returns(new List<AlbumDto> { new() { Id = 1, Name = "Best Of" } });
        _mediator.Setup<GetTracksByAlbumIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.load_failed", "Validation failed")));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenAlbumAsync("Best Of");

        // Assert
        Assert.False(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Never);
    }

    [Fact(DisplayName = "when_the_artist_track_request_fails_then_listen_artist_returns_false")]
    public async Task ListenArtistAsync_ShouldReturnFalse_WhenResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>()
                 .Returns(new List<ArtistDto> { new() { Id = 7, Name = "Artist X" } });
        _mediator.Setup<GetTracksByArtistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.load_failed", "Validation failed")));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenArtistAsync("Artist X");

        // Assert
        Assert.False(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Never);
    }

    [Fact(DisplayName = "when_the_genre_track_request_fails_then_listen_genre_returns_false")]
    public async Task ListenGenreAsync_ShouldReturnFalse_WhenResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>()
                 .Returns(new List<GenreDto> { new() { Id = 3, Name = "Rock" } });
        _mediator.Setup<GetTracksByGenreIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.load_failed", "Validation failed")));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenGenreAsync("Rock");

        // Assert
        Assert.False(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Never);
    }

    [Fact(DisplayName = "when_the_playlist_tracks_request_fails_then_listen_playlist_by_id_returns_false")]
    public async Task ListenPlaylistByIdAsync_ShouldReturnFalse_WhenResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetTracksByPlaylistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.failed", "Validation failed")));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenPlaylistByIdAsync(0);

        // Assert
        Assert.False(result);
        _player.Verify(p => p.LoadPlaylist(It.IsAny<List<TrackDto>>(), It.IsAny<TrackDto>()), Times.Never);
    }

    [Fact(DisplayName = "when_the_playlist_tracks_request_fails_then_listen_playlist_by_name_returns_false")]
    public async Task ListenPlaylistAsync_ShouldReturnFalse_WhenTracksResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>()
                 .Returns(new List<PlaylistHeaderDto> { new() { Id = 1, Name = "MyMix" } });
        _mediator.Setup<GetTracksByPlaylistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.failed", "Validation failed")));
        PlayerCommandService sut = BuildService();

        // Act
        bool result = await sut.ListenPlaylistAsync("MyMix");

        // Assert
        Assert.False(result);
    }

    [Theory(DisplayName = "SetVolume should ignore a non finite value")]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void SetVolume_ShouldIgnoreNonFiniteValue(double volume)
    {
        // Arrange
        PlayerCommandService sut = BuildService();

        // Act
        sut.SetVolume(volume);

        // Assert
        _player.VerifySet(p => p.Volume = It.IsAny<double>(), Times.Never);
    }

    [Theory(DisplayName = "Seek should ignore a non finite position")]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Seek_ShouldIgnoreNonFinitePosition(double position)
    {
        // Arrange
        _player.SetupGet(p => p.CanSeek).Returns(true);
        PlayerCommandService sut = BuildService();

        // Act
        sut.Seek(position);

        // Assert
        _player.VerifySet(p => p.Position = It.IsAny<double>(), Times.Never);
    }
}