using CleanArch.DevKit.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Features.LibraryHealth.Rows;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class GetLibraryHealthRequestHandlerTests
{
    private readonly Mock<ILibraryHealthRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<IAlbumPicture> _albumPicture = new(MockBehavior.Strict);
    private readonly Mock<IArtistPicture> _artistPicture = new(MockBehavior.Strict);
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));

    private static HealthTrackRow Track(long id = 1, int? trackNumber = 1, long? genreId = 1, long? albumId = 1, string file = "C:\\music\\album\\a.mp3")
    {
        return new HealthTrackRow(id, "Title", 1, "Artist", albumId, "Album", 200, file, 320_000, 1000, 44100, 16, trackNumber, genreId);
    }

    private static HealthAlbumRow Album(long id = 1, string path = "C:\\music\\album", int? year = 2000, long? genreId = 1, int trackCount = 1)
    {
        return new HealthAlbumRow(id, "Album " + id, path, year, genreId, 1, "Artist", trackCount);
    }

    private static HealthArtistRow Artist(long id = 1, string name = "Artist", int albumCount = 1)
    {
        return new HealthArtistRow(id, name, null, 3, albumCount);
    }

    private GetLibraryHealthRequestHandler CreateHandler(
        IReadOnlyList<HealthTrackRow>? tracks = null,
        IReadOnlyList<HealthAlbumRow>? albums = null,
        IReadOnlyList<HealthArtistRow>? artists = null,
        IReadOnlyList<HealthPlaylistRow>? playlists = null,
        IReadOnlyDictionary<long, string>? biographies = null)
    {
        _repository.Setup(r => r.GetTracksAsync(It.IsAny<CancellationToken>())).ReturnsAsync(tracks ?? []);
        _repository.Setup(r => r.GetAlbumsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(albums ?? []);
        _repository.Setup(r => r.GetArtistsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(artists ?? []);
        _repository.Setup(r => r.GetPlaylistsWithMissingTracksAsync(It.IsAny<CancellationToken>())).ReturnsAsync(playlists ?? []);
        _repository.Setup(r => r.GetArtistBiographiesAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(biographies ?? new Dictionary<long, string>());

        return new GetLibraryHealthRequestHandler(_repository.Object, _albumPicture.Object, _artistPicture.Object, _fileSystem.Object, _time);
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

    [Fact(DisplayName = "handler_reports_album_whose_tracks_moved_and_proposes_their_folder")]
    public async Task Handle_MovedAlbum_IsReportedWithItsNewFolder()
    {
        // Arrange
        _fileSystem.Setup(f => f.DirectoryExists("D:\\Music\\Sandmine")).Returns(true);
        var handler = CreateHandler(
            tracks: [Track(1, file: "D:\\Music\\Sandmine\\01.mp3"), Track(2, file: "D:\\Music\\Sandmine\\02.mp3")],
            albums: [Album(1, path: "D:\\Music\\[hed] Sandmine (2021)")]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var moved = Assert.Single(report.MovedAlbumFolders);
        Assert.Equal(1, moved.AlbumId);
        Assert.Equal("D:\\Music\\Sandmine", moved.NewFolder);
    }

    [Fact(DisplayName = "moved_album_is_not_listed_as_missing_cover")]
    public async Task Handle_MovedAlbum_IsNotAMissingCover()
    {
        // Arrange
        _albumPicture.Setup(p => p.PictureFileExists(It.IsAny<string>())).Returns(false);
        var handler = CreateHandler(
            tracks: [Track(1, albumId: 1, file: "D:\\Music\\New\\01.mp3"), Track(2, albumId: 2, file: "C:\\music\\album\\02.mp3")],
            albums: [Album(1, path: "D:\\Music\\Old"), Album(2)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var missing = Assert.Single(report.MissingCovers);
        Assert.Equal(2, missing.AlbumId);
        _albumPicture.Verify(p => p.PictureFileExists("D:\\Music\\Old"), Times.Never);
    }

    [Fact(DisplayName = "handler_reports_album_whose_stored_track_count_is_wrong")]
    public async Task Handle_WrongTrackCount_IsReported()
    {
        // Arrange
        _albumPicture.Setup(p => p.PictureFileExists(It.IsAny<string>())).Returns(true);
        var handler = CreateHandler(
            tracks: [Track(1, albumId: 1), Track(2, albumId: 1), Track(3, albumId: 2)],
            albums: [Album(1, trackCount: 1), Album(2, trackCount: 1)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var mismatch = Assert.Single(report.TrackCountMismatches);
        Assert.Equal(1, mismatch.AlbumId);
        Assert.Equal(1, mismatch.StoredCount);
        Assert.Equal(2, mismatch.ActualCount);
    }

    [Fact(DisplayName = "handler_reports_playlists_pointing_to_deleted_tracks")]
    public async Task Handle_PlaylistWithMissingTracks_IsReported()
    {
        // Arrange
        var handler = CreateHandler(playlists: [new HealthPlaylistRow(8, "Road trip", 3)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var playlist = Assert.Single(report.PlaylistsWithMissingTracks);
        Assert.Equal(8, playlist.PlaylistId);
        Assert.Equal("Road trip", playlist.Name);
        Assert.Equal(3, playlist.MissingCount);
    }

    [Fact(DisplayName = "handler_reports_missing_file_only_when_its_music_folder_is_reachable")]
    public async Task Handle_MissingFile_IsReportedOnlyWhenReachable()
    {
        // Arrange
        _albumPicture.Setup(p => p.PictureFileExists(It.IsAny<string>())).Returns(true);
        _fileSystem.Setup(f => f.DirectoryExists("C:\\music")).Returns(true);
        _fileSystem.Setup(f => f.DirectoryExists("E:\\music")).Returns(false);
        _fileSystem.Setup(f => f.FileExists("C:\\music\\album\\kept.mp3")).Returns(true);
        var handler = CreateHandler(
            tracks:
            [
                Track(1, file: "C:\\music\\album\\kept.mp3"),
                Track(2, file: "C:\\music\\album\\gone.mp3"),
                Track(3, file: "E:\\music\\album\\offline.mp3")
            ],
            albums: [Album(trackCount: 3)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var missing = Assert.Single(report.MissingTrackFiles);
        Assert.Equal(2, missing.TrackId);
        Assert.Equal("C:\\music\\album\\gone.mp3", missing.Path);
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
        _repository.Setup(r => r.GetPlaylistsWithMissingTracksAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(_repository.Object);
        services.AddSingleton(_albumPicture.Object);
        services.AddSingleton(_artistPicture.Object);
        services.AddSingleton(_fileSystem.Object);
        services.AddSingleton<TimeProvider>(_time);

        await using var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var report = await mediator.Send(new GetLibraryHealthRequest());

        // Assert
        Assert.Equal(2, report.TotalTracks);
    }

    [Fact(DisplayName = "handler_names_the_artist_whose_spelling_the_biography_writes")]
    public async Task Handle_NameGroup_GetsTheArtistNamedInTheBiography()
    {
        // Arrange
        var biographies = new Dictionary<long, string> { [1] = "Blink-182 is an American rock band." };
        var handler = CreateHandler(artists: [Artist(1, "Blink 182", 0), Artist(2, "Blink-182", 0)], biographies: biographies);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var group = Assert.Single(report.ArtistNameGroups);
        Assert.Equal(2, group.BiographyNamedArtistId);
        _repository.Verify(r => r.GetArtistBiographiesAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Order().SequenceEqual(new long[] { 1, 2 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "handler_names_no_artist_in_a_group_one_letter_apart")]
    public async Task Handle_ToCheckGroup_NamesNoArtist()
    {
        // Arrange
        var biographies = new Dictionary<long, string> { [1] = "Halestorm is an American rock band." };
        var handler = CreateHandler(artists: [Artist(1, "Alestorm", 0), Artist(2, "Halestorm", 0)], biographies: biographies);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var group = Assert.Single(report.ArtistNameGroups);
        Assert.Equal(EArtistNameMatch.ToCheck, group.Match);
        Assert.Null(group.BiographyNamedArtistId);
        _repository.Verify(r => r.GetArtistBiographiesAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "handler_reads_no_biography_when_no_name_collides")]
    public async Task Handle_NoNameGroup_ReadsNoBiography()
    {
        // Arrange
        var handler = CreateHandler(artists: [Artist(1, "Blink-182", 0), Artist(2, "Metallica", 0)]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        Assert.Empty(report.ArtistNameGroups);
        _repository.Verify(r => r.GetArtistBiographiesAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "handler_reports_albums_with_low_quality_files")]
    public async Task Handle_LowBitrateTracks_AreReportedByAlbum()
    {
        // Arrange
        var low = new HealthTrackRow(1, "Low", 1, "Artist", 1, "Album", 200, "a.mp3", 96_000, 1000, 0, 0, 1, 1);
        var good = new HealthTrackRow(2, "Good", 1, "Artist", 1, "Album", 200, "b.mp3", 320_000, 1000, 0, 0, 2, 1);
        var handler = CreateHandler(tracks: [low, good]);

        // Act
        var report = await handler.Handle(new GetLibraryHealthRequest(), CancellationToken.None);

        // Assert
        var album = Assert.Single(report.LowQualityAlbums);
        Assert.Equal(EQualityIssueKind.Low, album.Kind);
        Assert.Equal(1, album.AlbumId);
        Assert.Equal(2, album.TrackCount);
        Assert.Equal(96, album.MinKbps);
        Assert.Equal(1, Assert.Single(album.Tracks).TrackId);
    }
}