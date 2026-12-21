using Microsoft.Extensions.DependencyInjection;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Tag;
using Rok.Infrastructure.Migration;
using Rok.Infrastructure.Network;
using Rok.Infrastructure.Player;
using Rok.Infrastructure.Repositories;
using Rok.Infrastructure.Scrobbling;

namespace Rok.Infrastructure.UnitTests;

public class DependencyInjectionTests
{
    private static ServiceCollection Register()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(Path.GetTempPath());

        return services;
    }

    [Fact(DisplayName = "migration_19_is_registered")]
    public void AddInfrastructure_RegistersMigration19()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration19));
    }

    [Fact(DisplayName = "migration_20_is_registered")]
    public void AddInfrastructure_RegistersMigration20()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration20));
    }

    [Fact(DisplayName = "migration_21_is_registered")]
    public void AddInfrastructure_RegistersMigration21()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration21));
    }

    [Fact(DisplayName = "migration_22_is_registered")]
    public void AddInfrastructure_RegistersMigration22()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration22));
    }

    [Fact(DisplayName = "migration_23_is_registered")]
    public void AddInfrastructure_RegistersMigration23()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration23));
    }

    [Fact(DisplayName = "migration_24_is_registered")]
    public void AddInfrastructure_RegistersMigration24()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration24));
    }

    [Fact(DisplayName = "migration_25_is_registered")]
    public void AddInfrastructure_RegistersMigration25()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration25));
    }

    [Fact(DisplayName = "library_counter_repository_is_registered")]
    public void AddInfrastructure_RegistersLibraryCounterRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(ILibraryCounterRepository) && d.ImplementationType == typeof(LibraryCounterRepository));
    }

    [Fact(DisplayName = "pending_tag_write_repository_is_registered")]
    public void AddInfrastructure_RegistersPendingTagWriteRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IPendingTagWriteRepository) && d.ImplementationType == typeof(PendingTagWriteRepository));
    }

    [Fact(DisplayName = "genre_rename_repository_is_registered")]
    public void AddInfrastructure_RegistersGenreRenameRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IGenreRenameRepository) && d.ImplementationType == typeof(GenreRenameRepository));
    }

    [Fact(DisplayName = "genre_merge_repository_is_registered")]
    public void AddInfrastructure_RegistersGenreMergeRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IGenreMergeRepository) && d.ImplementationType == typeof(GenreMergeRepository));
    }

    [Fact(DisplayName = "album_edit_repository_is_registered")]
    public void AddInfrastructure_RegistersAlbumEditRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IAlbumEditRepository) && d.ImplementationType == typeof(AlbumEditRepository));
    }

    [Fact(DisplayName = "artist_genre_edit_repository_is_registered")]
    public void AddInfrastructure_RegistersArtistGenreEditRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IArtistGenreEditRepository) && d.ImplementationType == typeof(ArtistGenreEditRepository));
    }

    [Fact(DisplayName = "album_compilation_repository_is_registered")]
    public void AddInfrastructure_RegistersAlbumCompilationRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IAlbumCompilationRepository) && d.ImplementationType == typeof(AlbumCompilationRepository));
        Assert.Contains(services, d => d.ServiceType == typeof(ILibraryRepairRepository) && d.ImplementationType == typeof(LibraryRepairRepository));
    }

    [Fact(DisplayName = "album_merge_repository_is_registered")]
    public void AddInfrastructure_RegistersAlbumMergeRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IAlbumMergeRepository) && d.ImplementationType == typeof(AlbumMergeRepository));
    }

    [Fact(DisplayName = "artist_rename_repository_is_registered")]
    public void AddInfrastructure_RegistersArtistRenameRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IArtistRenameRepository) && d.ImplementationType == typeof(ArtistRenameRepository));
    }

    [Fact(DisplayName = "artist_merge_repository_is_registered")]
    public void AddInfrastructure_RegistersArtistMergeRepository()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IArtistMergeRepository) && d.ImplementationType == typeof(ArtistMergeRepository));
    }

    [Fact(DisplayName = "tag_writer_is_exposed_as_writer_and_recovery_through_one_singleton")]
    public void AddInfrastructure_ExposesTagWriterAndRecoveryThroughOneSingleton()
    {
        // Arrange
        var services = Register();
        services.AddLogging();
        using var provider = services.BuildServiceProvider();

        // Act
        var writer = provider.GetRequiredService<ITagWriter>();
        var recovery = provider.GetRequiredService<ITagWriteRecovery>();

        // Assert
        Assert.Same(writer, recovery);
        Assert.Same(writer, provider.GetRequiredService<ITagWriter>());
    }

    [Fact(DisplayName = "every_migration_target_version_is_unique")]
    public void AddInfrastructure_MigrationVersionsAreUnique()
    {
        // Act
        var services = Register();

        // Assert
        var versions = services
            .Where(d => d.ServiceType == typeof(IMigration) && d.ImplementationType is not null)
            .Select(d => ((IMigration)Activator.CreateInstance(d.ImplementationType!)!).TargetVersion)
            .ToList();

        Assert.Equal(versions.Count, versions.Distinct().Count());
        Assert.Contains(19, versions);
    }

    [Fact(DisplayName = "track_analysis_repository_is_registered_as_singleton")]
    public void AddInfrastructure_RegistersTrackAnalysisRepositoryAsSingleton()
    {
        // Act
        var services = Register();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(ITrackAnalysisRepository));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact(DisplayName = "migration_27_is_registered")]
    public void AddInfrastructure_RegistersMigration27()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration27));
    }

    [Fact(DisplayName = "migration_28_is_registered")]
    public void AddInfrastructure_RegistersMigration28()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IMigration) && d.ImplementationType == typeof(Migration28));
    }

    [Fact(DisplayName = "scrobble_queue_repository_is_registered_as_singleton")]
    public void AddInfrastructure_RegistersScrobbleQueueRepositoryAsSingleton()
    {
        // Act
        var services = Register();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IScrobbleQueueRepository));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact(DisplayName = "scrobble_credential_store_is_registered_as_singleton")]
    public void AddInfrastructure_RegistersScrobbleCredentialStoreAsSingleton()
    {
        // Act
        var services = Register();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IScrobbleCredentialStore));
        Assert.Equal(typeof(PasswordVaultCredentialStore), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact(DisplayName = "power_state_provider_is_registered_as_singleton")]
    public void AddInfrastructure_RegistersPowerStateProviderAsSingleton()
    {
        // Act
        var services = Register();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IPowerStateProvider));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact(DisplayName = "scrobble_service_client_is_registered_for_listenbrainz")]
    public void AddInfrastructure_RegistersListenBrainzScrobbleServiceClient()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Single(services, d => d.ServiceType == typeof(IScrobbleServiceClient));
        Assert.Contains(services, d => d.ServiceType == typeof(ListenBrainzClient));
    }

    [Fact(DisplayName = "scrobble_auth_client_is_registered")]
    public void AddInfrastructure_RegistersAuthClient()
    {
        // Act
        var services = Register();

        // Assert
        Assert.Single(services, d => d.ServiceType == typeof(IListenBrainzAuthClient));
    }

    [Fact(DisplayName = "network_status_provider_is_registered_as_singleton")]
    public void AddInfrastructure_RegistersNetworkStatusProviderAsSingleton()
    {
        // Act
        var services = Register();

        // Assert
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(INetworkStatusProvider));
        Assert.Equal(typeof(NetworkStatusProvider), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact(DisplayName = "audio_level_source_is_the_player_engine_instance")]
    public void AddInfrastructure_ExposesAudioLevelSourceThroughThePlayerEngineSingleton()
    {
        // Arrange
        var services = Register();
        services.AddLogging();
        using var provider = services.BuildServiceProvider();

        // Act
        var engine = provider.GetRequiredService<IPlayerEngine>();
        var levelSource = provider.GetRequiredService<IAudioLevelSource>();

        // Assert
        Assert.IsType<NAudioMediaPlayer>(engine);
        Assert.Same(engine, levelSource);
    }
}