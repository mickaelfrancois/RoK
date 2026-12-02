using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Tracks.Requests;
using Rok.ViewModels.Album.Services;
using Rok.ViewModels.Track;
using Rok.ViewModels.Tracks.Interfaces;

namespace Rok.PresentationTests.ViewModels.Album.Services;

public class AlbumDataLoaderTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<ITrackViewModelFactory> _vmFactory = new();

    private AlbumDataLoader BuildService() => new(_mediator, _vmFactory.Object, NullLogger<AlbumDataLoader>.Instance);

    [Fact(DisplayName = "LoadAlbumAsync should return the album when the mediator succeeds")]
    public async Task LoadAlbumAsync_ShouldReturnAlbum_WhenSuccess()
    {
        // Arrange
        AlbumDto album = new() { Id = 7, Name = "Greatest Hits" };
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Result<AlbumDto>.Ok(album));
        AlbumDataLoader sut = BuildService();

        // Act
        AlbumDto? result = await sut.LoadAlbumAsync(7);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Greatest Hits", result!.Name);
    }

    [Fact(DisplayName = "LoadAlbumAsync should return null when the mediator returns an error")]
    public async Task LoadAlbumAsync_ShouldReturnNull_WhenError()
    {
        // Arrange
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Result<AlbumDto>.Fail(new OperationError("album.not_found", "not found")));
        AlbumDataLoader sut = BuildService();

        // Act
        AlbumDto? result = await sut.LoadAlbumAsync(99);

        // Assert
        Assert.Null(result);
    }

    [Fact(DisplayName = "LoadTracksAsync should return an empty list when the album has no tracks")]
    public async Task LoadTracksAsync_ShouldReturnEmpty_WhenNoTracks()
    {
        // Arrange
        _mediator.Setup<GetTracksByAlbumIdRequest, Result<IEnumerable<TrackDto>>>().Returns(Result<IEnumerable<TrackDto>>.Ok(new List<TrackDto>()));
        AlbumDataLoader sut = BuildService();

        // Act
        List<TrackViewModel> result = await sut.LoadTracksAsync(7);

        // Assert
        Assert.Empty(result);
        _vmFactory.Verify(f => f.Create(), Times.Never);
    }

    [Fact(DisplayName = "ReloadAlbumAsync should return the album when the mediator succeeds")]
    public async Task ReloadAlbumAsync_ShouldReturnAlbum_WhenSuccess()
    {
        // Arrange
        AlbumDto album = new() { Id = 7 };
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Result<AlbumDto>.Ok(album));
        AlbumDataLoader sut = BuildService();

        // Act
        AlbumDto? result = await sut.ReloadAlbumAsync(7);

        // Assert
        Assert.NotNull(result);
    }

    [Fact(DisplayName = "ReloadAlbumAsync should return null when the mediator returns an error")]
    public async Task ReloadAlbumAsync_ShouldReturnNull_WhenError()
    {
        // Arrange
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Result<AlbumDto>.Fail(new OperationError("album.not_found", "not found")));
        AlbumDataLoader sut = BuildService();

        // Act
        AlbumDto? result = await sut.ReloadAlbumAsync(99);

        // Assert
        Assert.Null(result);
    }

    [Fact(DisplayName = "LoadListeningStatsAsync should return the stats from the mediator")]
    public async Task LoadListeningStatsAsync_ShouldReturnStats_FromMediator()
    {
        // Arrange
        ListeningStatsDto stats = new() { CompletedListenCount = 12 };
        _mediator.Setup<GetAlbumListeningStatsRequest, Result<ListeningStatsDto>>().Returns(Result<ListeningStatsDto>.Ok(stats));
        AlbumDataLoader sut = BuildService();

        // Act
        ListeningStatsDto result = await sut.LoadListeningStatsAsync(7);

        // Assert
        Assert.Same(stats, result);
        Assert.Single(_mediator.Sent<GetAlbumListeningStatsRequest>());
    }

    [Fact(DisplayName = "when_the_album_track_request_fails_then_an_empty_list_is_returned")]
    public async Task LoadTracksAsync_ShouldReturnEmpty_WhenResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetTracksByAlbumIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.load_failed", "Validation failed")));
        AlbumDataLoader sut = BuildService();

        // Act
        List<TrackViewModel> result = await sut.LoadTracksAsync(7);

        // Assert
        Assert.Empty(result);
        _vmFactory.Verify(f => f.Create(), Times.Never);
    }

    [Fact(DisplayName = "when_the_album_stats_request_fails_then_empty_stats_are_returned")]
    public async Task LoadListeningStatsAsync_ShouldReturnEmptyStats_WhenResultIsFailure()
    {
        // Arrange
        _mediator.Setup<GetAlbumListeningStatsRequest, Result<ListeningStatsDto>>().Returns(Result<ListeningStatsDto>.Fail(new OperationError("stats.failed", "Validation failed")));
        AlbumDataLoader sut = BuildService();

        // Act
        ListeningStatsDto result = await sut.LoadListeningStatsAsync(0);

        // Assert
        Assert.Equal(0, result.CompletedListenCount);
    }
}