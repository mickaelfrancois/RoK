using Microsoft.Extensions.DependencyInjection;
using Moq;
using Rok.Application;
using Rok.Application.Features.Albums.Compilation;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Albums.Merge;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Player.Mix;

namespace Rok.ApplicationTests;

public class DependencyInjectionTests
{
    [Fact(DisplayName = "mix_cue_provider_is_registered")]
    public void AddApplication_RegistersMixCueProvider()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IMixCueProvider));
        Assert.Equal(typeof(MixAnalysisService), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact(DisplayName = "artist_rename_service_is_registered")]
    public void AddApplication_RegistersArtistRenameService()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(ArtistRenameService));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "artist_file_rewriter_is_registered")]
    public void AddApplication_RegistersArtistFileRewriter()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(ArtistFileRewriter));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "track_file_tag_writer_is_registered")]
    public void AddApplication_RegistersTrackFileTagWriter()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(TrackFileTagWriter));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "artist_rename_handlers_are_registered")]
    public void AddApplication_RegistersArtistRenameHandlers()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<RenameArtistRequest, Result<ArtistRenameOutcome>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetArtistRenamePreviewRequest, Result<ArtistRenamePreview>>));
    }

    [Fact(DisplayName = "artist_merge_service_is_registered")]
    public void AddApplication_RegistersArtistMergeService()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(ArtistMergeService));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "artist_merge_handlers_are_registered")]
    public void AddApplication_RegistersArtistMergeHandlers()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<MergeArtistsRequest, Result<ArtistMergeOutcome>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetArtistMergePreviewRequest, Result<ArtistMergePreview>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetArtistOfficialNameRequest, Result<string>>));
    }

    [Fact(DisplayName = "album_edit_service_is_registered")]
    public void AddApplication_RegistersAlbumEditService()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(AlbumEditService));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "artist_genre_edit_service_is_registered")]
    public void AddApplication_RegistersArtistGenreEditService()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(ArtistGenreEditService));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "artist_genre_edit_handlers_are_registered")]
    public void AddApplication_RegistersArtistGenreEditHandlers()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetArtistGenreEditPreviewRequest, Result<ArtistGenreEditPreview>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<EditArtistGenreRequest, Result<AlbumTagWriteOutcome>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<ResumeArtistTagWriteRequest, Result<AlbumTagWriteOutcome>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetArtistPendingTagWriteRequest, Result<bool>>));
    }

    [Fact(DisplayName = "album_edit_handlers_are_registered")]
    public void AddApplication_RegistersAlbumEditHandlers()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetAlbumEditPreviewRequest, Result<AlbumEditPreview>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<EditAlbumTagsRequest, Result<AlbumTagWriteOutcome>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<ResumeAlbumTagWriteRequest, Result<AlbumTagWriteOutcome>>));
    }

    [Fact(DisplayName = "album_compilation_service_and_handler_are_registered")]
    public void AddApplication_RegistersAlbumCompilationServiceAndHandler()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(AlbumCompilationService));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<SetAlbumCompilationRequest, Result<AlbumTagWriteOutcome>>));
    }

    [Fact(DisplayName = "album_merge_service_is_registered")]
    public void AddApplication_RegistersAlbumMergeService()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(AlbumMergeService));
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact(DisplayName = "album_merge_handlers_are_registered")]
    public void AddApplication_RegistersAlbumMergeHandlers()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<GetAlbumMergePreviewRequest, Result<AlbumMergePreview>>));
        Assert.Contains(services, d => d.ServiceType == typeof(IRequestHandler<MergeAlbumsRequest, Result<AlbumTagWriteOutcome>>));
    }

    [Fact(DisplayName = "scrobbling_services_are_registered_as_singletons")]
    public void AddApplication_RegistersScrobblingServicesAsSingletons()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplication();

        // Assert
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == typeof(ScrobbleCoordinator)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == typeof(ScrobbleQueueFlusher)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == typeof(ScrobbleAccountService)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == typeof(IScrobbleQueueFlusher)).Lifetime);
    }

    [Fact(DisplayName = "scrobbling_services_are_resolvable_and_share_one_flusher")]
    public void AddApplication_ScrobblingServices_AreResolvable()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new Mock<IPlayerService>().Object);
        services.AddSingleton(new Mock<IScrobbleQueueRepository>().Object);
        services.AddSingleton(new Mock<IScrobbleCredentialStore>().Object);
        services.AddSingleton(new Mock<IListenBrainzAuthClient>().Object);
        services.AddSingleton(new Mock<INetworkStatusProvider>().Object);
        services.AddSingleton(new Mock<IScrobbleServiceClient>().Object);
        using ServiceProvider provider = services.BuildServiceProvider();

        // Act
        var coordinator = provider.GetRequiredService<ScrobbleCoordinator>();
        var flusher = provider.GetRequiredService<ScrobbleQueueFlusher>();
        var account = provider.GetRequiredService<ScrobbleAccountService>();

        // Assert
        Assert.NotNull(coordinator);
        Assert.NotNull(account);
        Assert.Same(flusher, provider.GetRequiredService<IScrobbleQueueFlusher>());
    }
}