using Moq;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Statistics;
using Rok.Application.Features.Statistics.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.ViewModels.Statistics;

namespace Rok.PresentationTests.ViewModels.Statistics;

public class StatisticsViewModelTests
{
    private readonly FakeMediator _mediator = new();

    public StatisticsViewModelTests()
    {
        _mediator.Setup<GetStatisticsRequest, UserStatisticsDto>().Returns(new UserStatisticsDto());
        _mediator.Setup<GetLyricsStatisticsRequest, LyricsStatisticsDto>().Returns(new LyricsStatisticsDto());
        _mediator.Setup<ResetGenreListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResetArtistListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResetAlbumListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResetTrackListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
    }

    [Fact(DisplayName = "statistics_are_not_loaded_until_asked")]
    public void IsLoaded_NewViewModel_IsFalse()
    {
        // Arrange
        // Act
        StatisticsViewModel sut = new(_mediator);

        // Assert
        Assert.False(sut.IsLoaded);
    }

    [Fact(DisplayName = "statistics_are_loaded_after_load")]
    public async Task LoadAsync_SetsIsLoaded()
    {
        // Arrange
        StatisticsViewModel sut = new(_mediator);

        // Act
        await sut.LoadAsync();

        // Assert
        Assert.True(sut.IsLoaded);
    }

    [Fact(DisplayName = "reset_does_not_reload_statistics_that_were_never_loaded")]
    public async Task ResetListenCount_NotLoaded_DoesNotReload()
    {
        // Arrange
        StatisticsViewModel sut = new(_mediator);

        // Act
        await sut.ResetListenCountCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(_mediator.Sent<GetStatisticsRequest>());
        Assert.Single(_mediator.Sent<ResetTrackListenCountRequest>());
    }

    [Fact(DisplayName = "reset_during_the_first_load_loads_the_statistics_again")]
    public async Task ResetListenCount_WhileLoading_Reloads()
    {
        // Arrange
        TaskCompletionSource firstLoad = new();
        int statisticsCalls = 0;
        Mock<IMediator> mediator = new();
        mediator
            .Setup(m => m.Send(It.IsAny<GetStatisticsRequest>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                if (Interlocked.Increment(ref statisticsCalls) == 1)
                    await firstLoad.Task;

                return new UserStatisticsDto();
            });
        mediator
            .Setup(m => m.Send(It.IsAny<GetLyricsStatisticsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LyricsStatisticsDto());
        mediator
            .Setup(m => m.Send(It.IsAny<ResetGenreListenCountRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<bool>.Ok(true));
        mediator
            .Setup(m => m.Send(It.IsAny<ResetArtistListenCountRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<bool>.Ok(true));
        mediator
            .Setup(m => m.Send(It.IsAny<ResetAlbumListenCountRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<bool>.Ok(true));
        mediator
            .Setup(m => m.Send(It.IsAny<ResetTrackListenCountRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<bool>.Ok(true));
        StatisticsViewModel sut = new(mediator.Object);
        Task load = sut.LoadAsync();

        // Act
        await sut.ResetListenCountCommand.ExecuteAsync(null);
        firstLoad.SetResult();
        await load;

        // Assert
        Assert.True(sut.IsLoaded);
        Assert.False(sut.IsLoading);
        Assert.Equal(2, statisticsCalls);
    }

    [Fact(DisplayName = "reset_reloads_statistics_that_were_loaded")]
    public async Task ResetListenCount_Loaded_Reloads()
    {
        // Arrange
        StatisticsViewModel sut = new(_mediator);
        await sut.LoadAsync();

        // Act
        await sut.ResetListenCountCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, _mediator.Sent<GetStatisticsRequest>().Count());
    }
}