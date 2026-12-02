using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Albums.Services;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Artists.Services;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;
using Rok.Import;
using Rok.Import.Models;
using Rok.Import.Services;

namespace Rok.ImportTests.Services;

public class PostImportApiEnrichmentTaskTests
{
    private static async Task<ArtistImport> BuildArtistImportAsync(int idCount)
    {
        long id = 1;
        Mock<IArtistRepository> repo = new();
        repo.Setup(r => r.AddAsync(It.IsAny<ArtistEntity>(), It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync(() => id++);
        ArtistImport artistImport = new(repo.Object, TimeProvider.System);

        for (int i = 0; i < idCount; i++)
            await artistImport.CreateAsync(new TrackFile { Artist = $"Artist{i}", FullPath = @"C:\m\t.mp3" }, null);

        return artistImport;
    }

    private static async Task<AlbumImport> BuildAlbumImportAsync(int idCount)
    {
        long id = 1;
        Mock<IAlbumRepository> repo = new();
        repo.Setup(r => r.AddAsync(It.IsAny<AlbumEntity>(), It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync(() => id++);
        AlbumImport albumImport = new(repo.Object, TimeProvider.System);

        for (int i = 0; i < idCount; i++)
            await albumImport.CreateAsync(new TrackFile { Album = $"Album{i}", Artist = "Artist", FullPath = @"C:\m\t.mp3" }, 1, null);

        return albumImport;
    }

    private static PostImportApiEnrichmentTask BuildTask(
        ArtistImport artistImport,
        AlbumImport albumImport,
        Mock<IArtistApiService> artistApi,
        Mock<IAlbumApiService> albumApi,
        FakeMediator mediator)
    {
        return new PostImportApiEnrichmentTask(
            artistImport,
            albumImport,
            artistApi.Object,
            albumApi.Object,
            Mock.Of<IArtistPictureService>(),
            Mock.Of<IAlbumPictureService>(),
            Mock.Of<IBackdropPicture>(),
            mediator,
            NullLogger<PostImportApiEnrichmentTask>.Instance);
    }

    [Fact(DisplayName = "RunAsync should not call any api service when no newly created ids exist")]
    public async Task RunAsync_ShouldNotCallAnyApiService_WhenNoNewlyCreatedIdsExist()
    {
        // Arrange
        ArtistImport artistImport = new(Mock.Of<IArtistRepository>(), TimeProvider.System);
        AlbumImport albumImport = new(Mock.Of<IAlbumRepository>(), TimeProvider.System);
        Mock<IArtistApiService> artistApi = new();
        Mock<IAlbumApiService> albumApi = new();
        FakeMediator mediator = new();
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, artistApi, albumApi, mediator);

        // Act
        await task.RunAsync(CancellationToken.None);

        // Assert
        artistApi.Verify(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<ArtistApiMergeMode>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Never);
        albumApi.Verify(s => s.GetAndUpdateAlbumDataAsync(It.IsAny<AlbumDto>(), It.IsAny<IAlbumPictureService>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "EnrichArtistsAsync should call the api service for each newly created artist id")]
    public async Task EnrichArtistsAsync_ShouldCallApiService_ForEachNewlyCreatedArtistId()
    {
        // Arrange
        ArtistImport artistImport = await BuildArtistImportAsync(2);
        AlbumImport albumImport = new(Mock.Of<IAlbumRepository>(), TimeProvider.System);
        Mock<IArtistApiService> artistApi = new();
        artistApi.Setup(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<ArtistApiMergeMode>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ArtistApiUpdateResult.None);
        FakeMediator mediator = new();
        mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
            .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 1, Name = "Artist" }));
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, artistApi, new(), mediator);

        // Act
        await task.EnrichArtistsAsync(CancellationToken.None);

        // Assert
        artistApi.Verify(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<ArtistApiMergeMode>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact(DisplayName = "EnrichAlbumsAsync should call the api service for each newly created album id")]
    public async Task EnrichAlbumsAsync_ShouldCallApiService_ForEachNewlyCreatedAlbumId()
    {
        // Arrange
        ArtistImport artistImport = new(Mock.Of<IArtistRepository>(), TimeProvider.System);
        AlbumImport albumImport = await BuildAlbumImportAsync(3);
        Mock<IAlbumApiService> albumApi = new();
        albumApi.Setup(s => s.GetAndUpdateAlbumDataAsync(It.IsAny<AlbumDto>(), It.IsAny<IAlbumPictureService>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AlbumApiUpdateResult.None);
        FakeMediator mediator = new();
        mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>()
            .Returns(Result<AlbumDto>.Ok(new AlbumDto { Id = 1, Name = "Album" }));
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, new(), albumApi, mediator);

        // Act
        await task.EnrichAlbumsAsync(CancellationToken.None);

        // Assert
        albumApi.Verify(s => s.GetAndUpdateAlbumDataAsync(It.IsAny<AlbumDto>(), It.IsAny<IAlbumPictureService>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact(DisplayName = "EnrichArtistsAsync should continue processing remaining artists when one throws")]
    public async Task EnrichArtistsAsync_ShouldContinue_WhenOneArtistThrows()
    {
        // Arrange
        ArtistImport artistImport = await BuildArtistImportAsync(2);
        AlbumImport albumImport = new(Mock.Of<IAlbumRepository>(), TimeProvider.System);
        Mock<IArtistApiService> artistApi = new();
        artistApi.SetupSequence(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<ArtistApiMergeMode>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromException<ArtistApiUpdateResult>(new InvalidOperationException("API failure")))
            .ReturnsAsync(ArtistApiUpdateResult.None);
        FakeMediator mediator = new();
        mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
            .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 1, Name = "Artist" }));
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, artistApi, new(), mediator);

        // Act — must not throw
        await task.EnrichArtistsAsync(CancellationToken.None);

        // Assert — second artist was still processed
        artistApi.Verify(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<ArtistApiMergeMode>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact(DisplayName = "artist_enrichment_after_import_uses_the_background_connection")]
    public async Task ArtistEnrichmentAfterImport_UsesTheBackgroundConnection()
    {
        // Arrange
        ArtistImport artistImport = await BuildArtistImportAsync(1);
        AlbumImport albumImport = new(Mock.Of<IAlbumRepository>(), TimeProvider.System);
        Mock<IArtistApiService> artistApi = new();
        artistApi.Setup(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), It.IsAny<ArtistApiMergeMode>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ArtistApiUpdateResult.None);
        FakeMediator mediator = new();
        mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>()
            .Returns(Result<ArtistDto>.Ok(new ArtistDto { Id = 1, Name = "Artist" }));
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, artistApi, new(), mediator);

        // Act
        await task.EnrichArtistsAsync(CancellationToken.None);

        // Assert
        GetArtistByIdRequest request = Assert.Single(mediator.Sent<GetArtistByIdRequest>());
        Assert.Equal(RepositoryConnectionKind.Background, request.Kind);
        artistApi.Verify(s => s.GetAndUpdateArtistDataAsync(It.IsAny<ArtistDto>(), It.IsAny<IArtistPictureService>(), It.IsAny<IBackdropPicture>(), ArtistApiMergeMode.Default, RepositoryConnectionKind.Background, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "album_enrichment_after_import_uses_the_background_connection")]
    public async Task AlbumEnrichmentAfterImport_UsesTheBackgroundConnection()
    {
        // Arrange
        ArtistImport artistImport = new(Mock.Of<IArtistRepository>(), TimeProvider.System);
        AlbumImport albumImport = await BuildAlbumImportAsync(1);
        Mock<IAlbumApiService> albumApi = new();
        albumApi.Setup(s => s.GetAndUpdateAlbumDataAsync(It.IsAny<AlbumDto>(), It.IsAny<IAlbumPictureService>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AlbumApiUpdateResult.None);
        FakeMediator mediator = new();
        mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>()
            .Returns(Result<AlbumDto>.Ok(new AlbumDto { Id = 1, Name = "Album" }));
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, new(), albumApi, mediator);

        // Act
        await task.EnrichAlbumsAsync(CancellationToken.None);

        // Assert
        GetAlbumByIdRequest request = Assert.Single(mediator.Sent<GetAlbumByIdRequest>());
        Assert.Equal(RepositoryConnectionKind.Background, request.Kind);
        albumApi.Verify(s => s.GetAndUpdateAlbumDataAsync(It.IsAny<AlbumDto>(), It.IsAny<IAlbumPictureService>(), RepositoryConnectionKind.Background, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "EnrichArtistsAsync should stop processing when cancellation is requested")]
    public async Task EnrichArtistsAsync_ShouldStop_WhenCancellationIsRequested()
    {
        // Arrange
        ArtistImport artistImport = await BuildArtistImportAsync(2);
        AlbumImport albumImport = new(Mock.Of<IAlbumRepository>(), TimeProvider.System);
        Mock<IArtistApiService> artistApi = new();
        FakeMediator mediator = new();
        using CancellationTokenSource cts = new();
        cts.Cancel();
        PostImportApiEnrichmentTask task = BuildTask(artistImport, albumImport, artistApi, new(), mediator);

        // Act
        await task.EnrichArtistsAsync(cts.Token);

        // Assert
        Assert.Empty(mediator.Sent<GetArtistByIdRequest>());
    }
}