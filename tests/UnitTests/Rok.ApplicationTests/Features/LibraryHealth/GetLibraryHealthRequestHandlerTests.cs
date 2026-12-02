using CleanArch.DevKit.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class GetLibraryHealthRequestHandlerTests
{
    private readonly Mock<ILibraryHealthRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<IAlbumPicture> _albumPicture = new(MockBehavior.Strict);
    private readonly Mock<IArtistPicture> _artistPicture = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));

    private static HealthTrackRow Track(long id = 1, int? trackNumber = 1, long? genreId = 1)
    {
        return new HealthTrackRow(id, "Title", 1, "Artist", 1, "Album", false, false, false, false, 200, "C:\\music\\a.mp3", 320, 1000, 44100, 16, trackNumber, genreId);
    }

    private static HealthAlbumRow Album(long id = 1, string path = "C:\\music\\album", int? year = 2000, long? genreId = 1)
    {
        return new HealthAlbumRow(id, "Album " + id, path, year, genreId, 1, "Artist");
    }

    private static HealthArtistRow Artist(long id = 1, string name = "Artist", int albumCount = 1)
    {
        return new HealthArtistRow(id, name, null, 3, albumCount);
    }

    private GetLibraryHealthRequestHandler CreateHandler(
        IReadOnlyList<HealthTrackRow>? tracks = null,
        IReadOnlyList<HealthAlbumRow>? albums = null,
        IReadOnlyList<HealthArtistRow>? artists = null)
    {
        _repository.Setup(r => r.GetTracksAsync(It.IsAny<CancellationToken>())).ReturnsAsync(tracks ?? []);
        _repository.Setup(r => r.GetAlbumsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(albums ?? []);
        _repository.Setup(r => r.GetArtistsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(artists ?? []);

        return new GetLibraryHealthRequestHandler(_repository.Object, _albumPicture.Object, _artistPicture.Object, _time);
    }

    [Fact(DisplayName = "handler_reports_album_without_cover")]
    public async Task Handle_AlbumWithoutCover_IsReported()
    {
        // Arrange
        _albumPicture.Setup(p => p.PictureFileExists("C:\\music\\album")).Returns(false);
        var handler = CreateHandler(albums: [Album()]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var missing = Assert.Single(report.MissingCovers);
        Assert.Equal(1, missing.AlbumId);
    }

    [Fact(DisplayName = "handler_skips_album_with_empty_path")]
    public async Task Handle_AlbumWithEmptyPath_DoesNotCallPicture()
    {
        // Arrange
        var handler = CreateHandler(albums: [Album(path: "")]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        Assert.Empty(report.MissingCovers);
        _albumPicture.Verify(p => p.PictureFileExists(It.IsAny<string>()), Times.Never);
    }

    [Fact(DisplayName = "handler_reports_artist_without_photo_only_when_it_has_an_album")]
    public async Task Handle_ArtistWithoutPhoto_OnlyWhenItHasAlbum()
    {
        // Arrange
        _artistPicture.Setup(p => p.PictureFileExists(It.IsAny<string>())).Returns(false);
        var handler = CreateHandler(artists: [Artist(1, "With album", 2), Artist(2, "No album", 0)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var reported = Assert.Single(report.ArtistsWithoutPhoto);
        Assert.Equal("With album", reported.Name);
        _artistPicture.Verify(p => p.PictureFileExists("No album"), Times.Never);
    }

    [Fact(DisplayName = "handler_skips_artist_with_empty_name")]
    public async Task Handle_ArtistWithEmptyName_DoesNotThrow()
    {
        // Arrange
        var handler = CreateHandler(artists: [Artist(1, ""), Artist(2, "   ")]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        Assert.Empty(report.ArtistsWithoutPhoto);
        Assert.Empty(report.ArtistNameGroups);
        _artistPicture.Verify(p => p.PictureFileExists(It.IsAny<string>()), Times.Never);
    }

    [Fact(DisplayName = "handler_lists_missing_number_year_and_genre")]
    public async Task Handle_MissingTags_AreListed()
    {
        // Arrange
        _albumPicture.Setup(p => p.PictureFileExists(It.IsAny<string>())).Returns(true);
        var handler = CreateHandler(
            tracks: [Track(1, trackNumber: null), Track(2, trackNumber: 0), Track(3, genreId: null), Track(4, genreId: 0), Track(5)],
            albums: [Album(1, year: null), Album(2, year: 0), Album(3, genreId: null), Album(4)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(2, report.IncompleteTags.Count(i => i.Kind == EIncompleteTagKind.MissingTrackNumber && !i.IsAlbum));
        Assert.Equal(2, report.IncompleteTags.Count(i => i.Kind == EIncompleteTagKind.MissingAlbumYear && i.IsAlbum));
        Assert.Equal(3, report.IncompleteTags.Count(i => i.Kind == EIncompleteTagKind.MissingGenre));
    }

    [Fact(DisplayName = "handler_stamps_analysis_time_and_totals")]
    public async Task Handle_StampsAnalysisTimeAndTotals()
    {
        // Arrange
        _albumPicture.Setup(p => p.PictureFileExists(It.IsAny<string>())).Returns(true);
        var handler = CreateHandler(tracks: [Track(1), Track(2), Track(3)], albums: [Album(1), Album(2)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(_time.GetUtcNow(), report.AnalyzedAt);
        Assert.Equal(3, report.TotalTracks);
        Assert.Equal(2, report.TotalAlbums);
    }

    [Fact(DisplayName = "handler_stops_when_cancelled")]
    public async Task Handle_Cancelled_Throws()
    {
        // Arrange
        var handler = CreateHandler(tracks: [Track()]);
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Handle(new GetLibraryHealthRequest(), cts.Token));
    }

    [Fact(DisplayName = "request_dispatches_through_generated_mediator")]
    public async Task Send_Request_ReachesHandlerThroughMediator()
    {
        // Arrange
        _repository.Setup(r => r.GetTracksAsync(It.IsAny<CancellationToken>())).ReturnsAsync([Track(1), Track(2)]);
        _repository.Setup(r => r.GetAlbumsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _repository.Setup(r => r.GetArtistsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(_repository.Object);
        services.AddSingleton(_albumPicture.Object);
        services.AddSingleton(_artistPicture.Object);
        services.AddSingleton<TimeProvider>(_time);

        await using var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var report = await mediator.Send(new GetLibraryHealthRequest());

        // Assert
        Assert.Equal(2, report.TotalTracks);
    }
}