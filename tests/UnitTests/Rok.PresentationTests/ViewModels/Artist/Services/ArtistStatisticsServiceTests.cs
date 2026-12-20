using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Services;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Player;
using Rok.Commons;
using Rok.Services;
using Rok.ViewModels.Album;
using Rok.ViewModels.Album.Services;
using Rok.ViewModels.Artist.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.Track;
using Rok.ViewModels.Tracks.Interfaces;

namespace Rok.PresentationTests.ViewModels.Artist.Services;

public class ArtistStatisticsServiceTests
{
    private readonly FakeMediator _mediator = new();

    private ArtistStatisticsService BuildService() => new(_mediator);

    private AlbumViewModel BuildAlbum(AlbumDto album)
    {
        Mock<IStringResourceProvider> resources = new();
        resources.Setup(r => r.GetString(It.IsAny<string>())).Returns(string.Empty);
        Mock<IDialogService> dialogService = new();
        Mock<IAppOptions> appOptions = new();

        AlbumViewModel viewModel = new(
            Mock.Of<IBackdropLoader>(),
            Mock.Of<ILastFmClient>(),
            new NavigationService(Mock.Of<ITelemetryClient>()),
            Mock.Of<IPlayerService>(),
            resources.Object,
            new AlbumDataLoader(_mediator, Mock.Of<ITrackViewModelFactory>(), NullLogger<AlbumDataLoader>.Instance),
            new AlbumPictureService(Mock.Of<IAlbumPicture>(), NullLogger<AlbumPictureService>.Instance),
            Mock.Of<IAlbumApiService>(),
            new AlbumStatisticsService(_mediator),
            Mock.Of<IDominantColorCalculator>(),
            new AlbumEditService(_mediator, dialogService.Object, appOptions.Object, resources.Object, Mock.Of<ITelemetryClient>(), NullLogger<AlbumEditService>.Instance),
            new AlbumReplaceService(Mock.Of<ILibraryHealthActions>(), resources.Object, Microsoft.Extensions.Options.Options.Create(new Rok.Application.Options.FeatureOptions())),
            appOptions.Object,
            Mock.Of<ITitleCasingService>(),
            dialogService.Object,
            Mock.Of<Rok.Application.Features.Playlists.PlaylistMenu.IPlaylistMenuService>(),
            new Messenger(),
            TimeProvider.System,
            Mock.Of<ITelemetryClient>(),
            NullLogger<AlbumViewModel>.Instance);

        viewModel.SetData(album);

        return viewModel;
    }

    private AlbumViewModel[] BuildCompilationsFlaggedLiveAndBestOf() =>
    [
        BuildAlbum(new AlbumDto { Id = 1, IsLive = true, IsCompilation = true }),
        BuildAlbum(new AlbumDto { Id = 2, IsBestOf = true, IsCompilation = true })
    ];

    [Fact(DisplayName = "when_a_live_or_best_of_album_is_also_a_compilation_then_need_update_matches_the_library_counters")]
    public void NeedUpdate_ShouldReturnFalse_WhenCompilationsAreAlsoLiveOrBestOf()
    {
        // Arrange
        ArtistDto artist = new() { AlbumCount = 0, LiveCount = 0, BestofCount = 0, CompilationCount = 2, TrackCount = 0 };
        ArtistStatisticsService sut = BuildService();

        // Act
        bool result = sut.NeedUpdate(artist, BuildCompilationsFlaggedLiveAndBestOf(), Array.Empty<TrackViewModel>());

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "when_a_live_or_best_of_album_is_also_a_compilation_then_the_update_counts_it_only_as_a_compilation")]
    public async Task UpdateIfNeededAsync_ShouldCountACompilationOnce_WhenItIsAlsoLiveOrBestOf()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, TrackCount = 5 };
        ArtistStatisticsService sut = BuildService();

        // Act
        await sut.UpdateIfNeededAsync(artist, BuildCompilationsFlaggedLiveAndBestOf(), Array.Empty<TrackViewModel>());

        // Assert
        UpdateArtistStatisticsRequest sent = Assert.Single(_mediator.Sent<UpdateArtistStatisticsRequest>());
        Assert.Equal(0, sent.LiveCount);
        Assert.Equal(0, sent.BestOfCount);
        Assert.Equal(2, sent.CompilationCount);
    }

    [Fact(DisplayName = "NeedUpdate should return false when all counts already match")]
    public void NeedUpdate_ShouldReturnFalse_WhenAllCountsMatch()
    {
        // Arrange
        ArtistDto artist = new() { AlbumCount = 0, LiveCount = 0, CompilationCount = 0, BestofCount = 0, TrackCount = 0 };
        ArtistStatisticsService sut = BuildService();

        // Act
        bool result = sut.NeedUpdate(artist, Array.Empty<AlbumViewModel>(), Array.Empty<TrackViewModel>());

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "NeedUpdate should return true when track count differs")]
    public void NeedUpdate_ShouldReturnTrue_WhenTrackCountDiffers()
    {
        // Arrange
        ArtistDto artist = new() { TrackCount = 5 };
        ArtistStatisticsService sut = BuildService();

        // Act
        bool result = sut.NeedUpdate(artist, Array.Empty<AlbumViewModel>(), Array.Empty<TrackViewModel>());

        // Assert
        Assert.True(result);
    }

    [Fact(DisplayName = "UpdateIfNeededAsync should not send a command when stats already match")]
    public async Task UpdateIfNeededAsync_ShouldSkip_WhenStatsMatch()
    {
        // Arrange
        ArtistDto artist = new() { AlbumCount = 0, LiveCount = 0, CompilationCount = 0, BestofCount = 0, TrackCount = 0 };
        ArtistStatisticsService sut = BuildService();

        // Act
        bool result = await sut.UpdateIfNeededAsync(artist, Array.Empty<AlbumViewModel>(), Array.Empty<TrackViewModel>());

        // Assert
        Assert.False(result);
        Assert.Empty(_mediator.Sent<UpdateArtistStatisticsRequest>());
    }

    [Fact(DisplayName = "UpdateIfNeededAsync should send a command and reset counts when stats differ from empty inputs")]
    public async Task UpdateIfNeededAsync_ShouldUpdate_WhenStatsDiffer()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, TrackCount = 5, AlbumCount = 2, BestofCount = 1 };
        ArtistStatisticsService sut = BuildService();

        // Act
        bool result = await sut.UpdateIfNeededAsync(artist, Array.Empty<AlbumViewModel>(), Array.Empty<TrackViewModel>());

        // Assert
        Assert.True(result);
        Assert.Equal(0, artist.TrackCount);
        Assert.Equal(0, artist.AlbumCount);
        UpdateArtistStatisticsRequest sent = Assert.Single(_mediator.Sent<UpdateArtistStatisticsRequest>());
        Assert.Equal(1, sent.Id);
        Assert.Equal(0, sent.TrackCount);
        Assert.Equal(0, sent.AlbumCount);
    }
}