using CleanArch.DevKit.Mediator;
using CleanArch.DevKit.Mediator.Results;
using CleanArch.DevKit.Mediator.Results.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Rok.Application;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Entities;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class LibraryRepairRequestHandlerTests
{
    private readonly Mock<ILibraryRepairRepository> _repair = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IFileSystem> _fileSystem = new();

    private RemoveMissingTracksRequestHandler CreateRemoveHandler() => new(_tracks.Object, _repair.Object, _fileSystem.Object);

    private void GivenTrack(long id, string file, long? albumId = 10, long? artistId = 20, long? genreId = 30)
    {
        _tracks.Setup(t => t.GetByIdAsync(id, It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync(new TrackEntity { Id = id, MusicFile = file, AlbumId = albumId, ArtistId = artistId, GenreId = genreId });
    }

    [Fact(DisplayName = "recount_sends_each_album_once")]
    public async Task Recount_SendsDistinctAlbums()
    {
        // Arrange
        _repair.Setup(r => r.RecountAlbumsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);
        var handler = new RecountAlbumTracksRequestHandler(_repair.Object);

        // Act
        var result = await handler.Handle(new RecountAlbumTracksRequest([1, 2, 1]), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(2, result.Value);
        _repair.Verify(r => r.RecountAlbumsAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 1, 2 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "playlist_cleanup_returns_the_removed_entries")]
    public async Task RemovePlaylistEntries_ReturnsRemovedCount()
    {
        // Arrange
        _repair.Setup(r => r.RemoveMissingPlaylistEntriesAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(41);
        var handler = new RemoveMissingPlaylistEntriesRequestHandler(_repair.Object);

        // Act
        var result = await handler.Handle(new RemoveMissingPlaylistEntriesRequest([4, 5]), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(41, result.Value);
    }

    [Fact(DisplayName = "track_still_missing_is_removed_then_owners_are_refreshed")]
    public async Task RemoveMissingTracks_StillMissing_IsRemoved()
    {
        // Arrange
        GivenTrack(1, "D:\\Music\\Album\\01.mp3");
        _fileSystem.Setup(f => f.DirectoryExists("D:\\Music")).Returns(true);
        _fileSystem.Setup(f => f.FileExists(It.IsAny<string>())).Returns(false);
        _tracks.Setup(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await CreateRemoveHandler().Handle(new RemoveMissingTracksRequest([1]), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(1, result.Value);
        _tracks.Verify(t => t.DeleteTracksAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 1 })), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Once);
        _repair.Verify(r => r.RefreshAfterTrackRemovalAsync(
            It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 10 })),
            It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 20 })),
            It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 30 })),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "track_whose_file_is_back_is_kept")]
    public async Task RemoveMissingTracks_FileBack_IsKept()
    {
        // Arrange
        GivenTrack(1, "D:\\Music\\Album\\01.mp3");
        _fileSystem.Setup(f => f.DirectoryExists("D:\\Music")).Returns(true);
        _fileSystem.Setup(f => f.FileExists("D:\\Music\\Album\\01.mp3")).Returns(true);

        // Act
        var result = await CreateRemoveHandler().Handle(new RemoveMissingTracksRequest([1]), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(0, result.Value);
        _tracks.Verify(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Never);
        _repair.Verify(r => r.RefreshAfterTrackRemovalAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "track_of_an_unplugged_drive_is_kept")]
    public async Task RemoveMissingTracks_UnreachableFolder_IsKept()
    {
        // Arrange
        GivenTrack(1, "E:\\Music\\Album\\01.mp3");
        _fileSystem.Setup(f => f.DirectoryExists(It.IsAny<string>())).Returns(false);
        _fileSystem.Setup(f => f.FileExists(It.IsAny<string>())).Returns(false);

        // Act
        var result = await CreateRemoveHandler().Handle(new RemoveMissingTracksRequest([1]), CancellationToken.None);

        // Assert
        Assert.Equal(0, result.Value);
        _tracks.Verify(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "unknown_track_is_ignored")]
    public async Task RemoveMissingTracks_UnknownTrack_IsIgnored()
    {
        // Arrange / Act
        var result = await CreateRemoveHandler().Handle(new RemoveMissingTracksRequest([99]), CancellationToken.None);

        // Assert
        Assert.Equal(0, result.Value);
        _tracks.Verify(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "repair_requests_without_ids_are_rejected_by_their_validators")]
    public async Task Validators_RejectEmptyOrInvalidIds()
    {
        // Arrange
        var recount = new RecountAlbumTracksRequestValidator();
        var playlists = new RemoveMissingPlaylistEntriesRequestValidator();
        var tracks = new RemoveMissingTracksRequestValidator();

        // Act
        ValidationResult emptyRecount = await recount.ValidateAsync(new RecountAlbumTracksRequest([]), CancellationToken.None);
        ValidationResult zeroPlaylist = await playlists.ValidateAsync(new RemoveMissingPlaylistEntriesRequest([0]), CancellationToken.None);
        ValidationResult emptyTracks = await tracks.ValidateAsync(new RemoveMissingTracksRequest([]), CancellationToken.None);
        ValidationResult validTracks = await tracks.ValidateAsync(new RemoveMissingTracksRequest([1]), CancellationToken.None);

        // Assert
        Assert.False(emptyRecount.IsValid);
        Assert.False(zeroPlaylist.IsValid);
        Assert.False(emptyTracks.IsValid);
        Assert.True(validTracks.IsValid);
    }

    [Fact(DisplayName = "repair_request_typed_as_its_interface_reaches_its_handler_through_the_mediator")]
    public async Task Send_RequestTypedAsInterface_ReachesHandler()
    {
        // Arrange
        _repair.Setup(r => r.RecountAlbumsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(_repair.Object);

        await using var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        IRequest<Result<int>> valid = new RecountAlbumTracksRequest([3]);
        IRequest<Result<int>> invalid = new RecountAlbumTracksRequest([]);

        // Act
        var ok = await mediator.Send(valid);
        var refused = await mediator.Send(invalid);

        // Assert
        ok.Should().BeSuccess();
        refused.Should().BeFailure();
        _repair.Verify(r => r.RecountAlbumsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}