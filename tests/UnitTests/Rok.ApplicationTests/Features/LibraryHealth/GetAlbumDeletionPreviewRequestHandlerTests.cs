using CleanArch.DevKit.Mediator.Results.Testing;
using Moq;
using Rok.Application.Errors;
using Rok.Application.Features.LibraryHealth.Deletion;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Domain.Entities;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class GetAlbumDeletionPreviewRequestHandlerTests
{
    private const string Root = "D:\\Music";
    private const string Folder = "D:\\Music\\Album";

    private readonly Mock<IAlbumRepository> _albums = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<ILibraryRepairRepository> _repair = new();
    private readonly Mock<IFolderResolver> _folders = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IRecycleBin> _recycleBin = new();

    public GetAlbumDeletionPreviewRequestHandlerTests()
    {
        _albums.Setup(a => a.GetByIdAsync(7, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(new AlbumEntity { Id = 7, Name = "Album" });
        _options.SetupGet(o => o.LibraryTokens).Returns(["token"]);
        _folders.Setup(f => f.GetPathFromTokenAsync("token")).ReturnsAsync([Root]);
        _player.SetupGet(p => p.Playlist).Returns([]);
        _recycleBin.Setup(r => r.CanRecycle(It.IsAny<string>())).Returns(true);
        _fileSystem.Setup(f => f.DirectoryExists(Folder)).Returns(true);
        _fileSystem.Setup(f => f.GetFilesAsync(Folder, "*", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync([$"{Folder}\\01.mp3", $"{Folder}\\02.mp3", $"{Folder}\\cover.jpg"]);
        _fileSystem.Setup(f => f.GetFileLength(It.IsAny<string>())).Returns(100);
        _repair.Setup(r => r.CountPlaylistsOfTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);
    }

    private GetAlbumDeletionPreviewRequestHandler CreateHandler()
    {
        var builder = new AlbumDeletionPlanBuilder(_folders.Object, _options.Object, _fileSystem.Object, _player.Object, _recycleBin.Object);

        return new(_albums.Object, _tracks.Object, _repair.Object, builder);
    }

    private void GivenTracks(params TrackEntity[] tracks)
    {
        _tracks.Setup(t => t.GetByAlbumIdAsync(7, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(tracks);
    }

    private static TrackEntity Track(long id, int listens, int score)
    {
        return new TrackEntity { Id = id, AlbumId = 7, MusicFile = $"{Folder}\\0{id}.mp3", ListenCount = listens, Score = score, Size = 100 };
    }

    [Fact(DisplayName = "preview_lists_targets_count_size_and_losses")]
    public async Task Handle_AlbumAloneInFolder_ReturnsPlanAndLosses()
    {
        // Arrange
        GivenTracks(Track(1, 3, 4), Track(2, 5, 0));

        // Act
        var result = await CreateHandler().Handle(new GetAlbumDeletionPreviewRequest(7), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        var preview = result.Value;
        Assert.Equal("Album", preview.AlbumName);
        Assert.Equal(new DeletionTarget(Folder, EDeletionTargetKind.Folder, 3, 300), Assert.Single(preview.Plan.Targets));
        Assert.Equal(8, preview.ListenCount);
        Assert.Equal(1, preview.RatedTrackCount);
        Assert.Equal(2, preview.PlaylistCount);
    }

    [Fact(DisplayName = "preview_uses_all_album_tracks_not_only_low_quality_ones")]
    public async Task Handle_AlbumWithHealthyTrack_IncludesItInTrackIds()
    {
        // Arrange
        GivenTracks(Track(1, 0, 0), Track(2, 0, 0));

        // Act
        var result = await CreateHandler().Handle(new GetAlbumDeletionPreviewRequest(7), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal([1L, 2L], result.Value.Plan.TrackIds.Order());
        _tracks.Verify(t => t.GetByAlbumIdAsync(7, It.IsAny<RepositoryConnectionKind>()), Times.Once);
    }

    [Fact(DisplayName = "preview_refused_when_a_track_is_playing")]
    public async Task Handle_TrackOfAlbumPlaying_IsRefused()
    {
        // Arrange
        GivenTracks(Track(1, 0, 0));
        _player.SetupGet(p => p.CurrentTrack).Returns(new TrackDto { Id = 1, AlbumId = 7 });

        // Act
        var result = await CreateHandler().Handle(new GetAlbumDeletionPreviewRequest(7), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.delete.in_playback");
    }

    [Fact(DisplayName = "preview_refused_when_a_track_is_queued")]
    public async Task Handle_TrackOfAlbumQueued_IsRefused()
    {
        // Arrange
        GivenTracks(Track(1, 0, 0));
        _player.SetupGet(p => p.Playlist).Returns([new TrackDto { Id = 1, AlbumId = 7 }]);

        // Act
        var result = await CreateHandler().Handle(new GetAlbumDeletionPreviewRequest(7), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.delete.in_playback");
    }

    [Fact(DisplayName = "preview_refused_when_a_target_has_no_recycle_bin")]
    public async Task Handle_VolumeWithoutRecycleBin_IsRefused()
    {
        // Arrange
        GivenTracks(Track(1, 0, 0));
        _recycleBin.Setup(r => r.CanRecycle(It.IsAny<string>())).Returns(false);

        // Act
        var result = await CreateHandler().Handle(new GetAlbumDeletionPreviewRequest(7), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.delete.no_recycle_bin");
    }

    [Fact(DisplayName = "preview_unknown_album_returns_not_found")]
    public async Task Handle_UnknownAlbum_ReturnsNotFound()
    {
        // Arrange
        _albums.Setup(a => a.GetByIdAsync(9, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync((AlbumEntity?)null);

        // Act
        var result = await CreateHandler().Handle(new GetAlbumDeletionPreviewRequest(9), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("album.not_found");
    }

    [Fact(DisplayName = "invalid_album_id_returns_validation_failure")]
    public async Task Validator_InvalidAlbumId_Fails()
    {
        // Arrange
        var validator = new GetAlbumDeletionPreviewRequestValidator();

        // Act
        var result = await validator.ValidateAsync(new GetAlbumDeletionPreviewRequest(0), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }
}