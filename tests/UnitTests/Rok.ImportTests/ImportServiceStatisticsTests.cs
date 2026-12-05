using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Albums.Services;
using Rok.Application.Features.Artists.Services;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Services;
using Rok.Import;
using Rok.Import.Services;

namespace Rok.ImportTests;

public class ImportServiceStatisticsTests
{
    private const long AlbumId = 1;

    private readonly Mock<ILibraryCounterRepository> _libraryCounterRepository = new();
    private readonly ImportTrackingService _trackingService = new();
    private bool _importTouchesAnAlbum;
    private readonly ImportService _sut;

    public ImportServiceStatisticsTests()
    {
        Mock<IAppOptions> options = new();
        options.SetupGet(o => o.LibraryTokens).Returns(["token"]);

        Mock<IFolderResolver> folderResolver = new();
        folderResolver.Setup(f => f.GetPathFromTokenAsync(It.IsAny<string>())).ReturnsAsync([]);

        Mock<ITrackRepository> trackRepository = new();
        trackRepository.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync(Enumerable.Empty<TrackEntity>());

        Mock<IAlbumRepository> albumRepository = new();
        albumRepository.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>()))
            .Returns(() =>
            {
                if (_importTouchesAnAlbum)
                    _trackingService.AlbumUpdated(AlbumId);

                return Task.FromResult(Enumerable.Empty<AlbumEntity>());
            });

        Mock<IArtistRepository> artistRepository = new();
        Mock<IGenreRepository> genreRepository = new();
        Mock<IMessenger> messenger = new();
        FakeTimeProvider timeProvider = new();

        TrackImport trackImport = new(trackRepository.Object);
        AlbumImport albumImport = new(albumRepository.Object, timeProvider);
        ArtistImport artistImport = new(artistRepository.Object, timeProvider);
        GenreImport genreImport = new(genreRepository.Object, timeProvider);

        _sut = new ImportService(
            folderResolver.Object,
            options.Object,
            _libraryCounterRepository.Object,
            trackImport,
            genreImport,
            albumImport,
            artistImport,
            Mock.Of<ICleanLibrary>(),
            Mock.Of<ITelemetryClient>(),
            new ImportProgressService(messenger.Object),
            _trackingService,
            new FileSystemService(NullLogger<FileSystemService>.Instance),
            (FolderImportProcessor)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FolderImportProcessor)),
            new PostImportDominantColorTask(Mock.Of<IDominantColorCalculator>(), albumRepository.Object, Mock.Of<IAlbumPictureService>(), artistRepository.Object, Mock.Of<IArtistPictureService>(), NullLogger<PostImportDominantColorTask>.Instance),
            new PostImportApiEnrichmentTask(artistImport, albumImport, Mock.Of<IArtistApiService>(), Mock.Of<IAlbumApiService>(), Mock.Of<IArtistPictureService>(), Mock.Of<IAlbumPictureService>(), Mock.Of<IBackdropPicture>(), new FakeMediator(), NullLogger<PostImportApiEnrichmentTask>.Instance),
            new ImportMessageThrottler(),
            new LibraryWriteGate(),
            NullLogger<ImportService>.Instance);
    }

    [Fact(DisplayName = "when_the_import_touches_the_library_it_recounts_every_counter_once")]
    public async Task ImportAsync_LibraryChanged_RecountsAllCountersOnce()
    {
        // Arrange
        _importTouchesAnAlbum = true;

        // Act
        await _sut.ImportAsync(CancellationToken.None);

        // Assert
        _libraryCounterRepository.Verify(r => r.RecountAllAsync(CancellationToken.None), Times.Once);
    }

    [Fact(DisplayName = "when_the_import_changes_nothing_it_skips_the_recount")]
    public async Task ImportAsync_NothingChanged_SkipsRecount()
    {
        // Arrange
        _importTouchesAnAlbum = false;

        // Act
        await _sut.ImportAsync(CancellationToken.None);

        // Assert
        _libraryCounterRepository.Verify(r => r.RecountAllAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "when_the_import_is_cancelled_after_touching_the_library_it_still_recounts")]
    public async Task ImportAsync_CancelledAfterChanges_StillRecountsWithoutToken()
    {
        // Arrange
        _importTouchesAnAlbum = true;
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        // Act
        await _sut.ImportAsync(cts.Token);

        // Assert
        _libraryCounterRepository.Verify(r => r.RecountAllAsync(CancellationToken.None), Times.Once);
    }
}