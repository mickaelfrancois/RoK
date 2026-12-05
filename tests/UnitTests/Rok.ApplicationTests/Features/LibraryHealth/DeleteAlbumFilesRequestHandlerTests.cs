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

public class DeleteAlbumFilesRequestHandlerTests
{
    private const string Root = "D:\\Music";
    private const string Folder = "D:\\Music\\Album";

    private static readonly DeletionTarget ConfirmedFolder = new(Folder, EDeletionTargetKind.Folder, 3, 300);

    private readonly Mock<IAlbumRepository> _albums = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<ILibraryRepairRepository> _repair = new();
    private readonly Mock<IFolderResolver> _folders = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IRecycleBin> _recycleBin = new();

    public DeleteAlbumFilesRequestHandlerTests()
    {
        _albums.Setup(a => a.GetByIdAsync(7, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(new AlbumEntity { Id = 7, Name = "Album" });
        _options.SetupGet(o => o.LibraryTokens).Returns(["token"]);
        _folders.Setup(f => f.GetPathFromTokenAsync("token")).ReturnsAsync([Root]);
        _player.SetupGet(p => p.Playlist).Returns([]);
        _recycleBin.Setup(r => r.CanRecycle(It.IsAny<string>())).Returns(true);
        _recycleBin.Setup(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RecycleResult(true, 0, false));
        _fileSystem.Setup(f => f.DirectoryExists(Folder)).Returns(true);
        _fileSystem.Setup(f => f.GetFilesAsync(Folder, "*", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync([$"{Folder}\\01.mp3", $"{Folder}\\02.mp3", $"{Folder}\\cover.jpg"]);
        _fileSystem.Setup(f => f.GetFileLength(It.IsAny<string>())).Returns(100);
        _fileSystem.Setup(f => f.FileExists(It.IsAny<string>())).Returns(false);
        _tracks.Setup(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);
    }

    private DeleteAlbumFilesRequestHandler CreateHandler()
    {
        var builder = new AlbumDeletionPlanBuilder(_folders.Object, _options.Object, _fileSystem.Object, _player.Object, _recycleBin.Object);

        return new(_albums.Object, _tracks.Object, _repair.Object, _fileSystem.Object, _recycleBin.Object, builder);
    }

    private void GivenTwoTracks()
    {
        _tracks.Setup(t => t.GetByAlbumIdAsync(7, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([Track(1), Track(2)]);
    }

    private static TrackEntity Track(long id)
    {
        return new TrackEntity { Id = id, AlbumId = 7, ArtistId = 3, GenreId = 4, MusicFile = $"{Folder}\\0{id}.mp3", Size = 100 };
    }

    private static DeleteAlbumFilesRequest Request(params DeletionTarget[] targets)
    {
        return new DeleteAlbumFilesRequest(7, targets);
    }

    [Fact(DisplayName = "delete_sends_targets_then_removes_gone_tracks")]
    public async Task Handle_ConfirmedPlan_RecyclesThenDeletesThenRefreshes()
    {
        // Arrange
        GivenTwoTracks();
        var recycleBin = new Mock<IRecycleBin>(MockBehavior.Strict);
        var tracks = new Mock<ITrackRepository>(MockBehavior.Strict);
        var repair = new Mock<ILibraryRepairRepository>(MockBehavior.Strict);
        var sequence = new MockSequence();
        recycleBin.Setup(r => r.CanRecycle(It.IsAny<string>())).Returns(true);
        recycleBin.InSequence(sequence).Setup(r => r.SendToRecycleBinAsync(Folder, It.IsAny<CancellationToken>())).ReturnsAsync(new RecycleResult(true, 0, false));
        tracks.Setup(t => t.GetByAlbumIdAsync(7, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([Track(1), Track(2)]);
        tracks.InSequence(sequence).Setup(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);
        repair.InSequence(sequence).Setup(r => r.RefreshAfterTrackRemovalAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _albums.SetupSequence(a => a.GetByIdAsync(7, It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync(new AlbumEntity { Id = 7, Name = "Album" })
            .ReturnsAsync((AlbumEntity?)null);
        var builder = new AlbumDeletionPlanBuilder(_folders.Object, _options.Object, _fileSystem.Object, _player.Object, recycleBin.Object);
        var handler = new DeleteAlbumFilesRequestHandler(_albums.Object, tracks.Object, repair.Object, _fileSystem.Object, recycleBin.Object, builder);

        // Act
        var result = await handler.Handle(Request(ConfirmedFolder), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(2, result.Value.RemovedTrackCount);
        Assert.True(result.Value.AlbumRemoved);
        Assert.Empty(result.Value.FailedFiles);
        tracks.Verify(t => t.DeleteTracksAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Order().SequenceEqual(new long[] { 1, 2 })), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Once);
        repair.Verify(r => r.RefreshAfterTrackRemovalAsync(new long[] { 7 }, new long[] { 3 }, new long[] { 4 }, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "locked_file_keeps_its_track_and_is_reported")]
    public async Task Handle_FileStillOnDisk_KeepsTrackAndReportsIt()
    {
        // Arrange
        GivenTwoTracks();
        _fileSystem.Setup(f => f.FileExists($"{Folder}\\02.mp3")).Returns(true);

        // Act
        var result = await CreateHandler().Handle(Request(ConfirmedFolder), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(1, result.Value.RemovedTrackCount);
        Assert.Equal([$"{Folder}\\02.mp3"], result.Value.FailedFiles);
        _tracks.Verify(t => t.DeleteTracksAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 1 })), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "recycle_failure_on_every_target_changes_nothing_in_database")]
    public async Task Handle_EveryFileStillOnDisk_NeverTouchesDatabase()
    {
        // Arrange
        GivenTwoTracks();
        _fileSystem.Setup(f => f.FileExists(It.IsAny<string>())).Returns(true);
        _recycleBin.Setup(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RecycleResult(false, 5, false));

        // Act
        var result = await CreateHandler().Handle(Request(ConfirmedFolder), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(0, result.Value.RemovedTrackCount);
        Assert.False(result.Value.AlbumRemoved);
        Assert.Equal(2, result.Value.FailedFiles.Count);
        _tracks.Verify(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Never);
        _repair.Verify(r => r.RefreshAfterTrackRemovalAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory(DisplayName = "unresolved_library_roots_never_send_a_folder")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_LibraryRootsUnresolved_SendsFilesNotFolder(bool noToken)
    {
        // Arrange
        GivenTwoTracks();
        _options.SetupGet(o => o.LibraryTokens).Returns(noToken ? [] : ["token", "broken"]);
        _folders.Setup(f => f.GetPathFromTokenAsync("broken")).ReturnsAsync([]);
        var confirmed = new[] { new DeletionTarget($"{Folder}\\01.mp3", EDeletionTargetKind.File, 1, 100), new DeletionTarget($"{Folder}\\02.mp3", EDeletionTargetKind.File, 1, 100) };

        // Act
        var folderResult = await CreateHandler().Handle(Request(ConfirmedFolder), CancellationToken.None);
        var fileResult = await CreateHandler().Handle(Request(confirmed), CancellationToken.None);

        // Assert
        folderResult.Should().BeFailure().And.HaveErrorWithCode("album.delete.plan_changed");
        fileResult.Should().BeSuccess();
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(Folder, It.IsAny<CancellationToken>()), Times.Never);
        _recycleBin.Verify(r => r.SendToRecycleBinAsync($"{Folder}\\01.mp3", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "exception_after_the_first_recycle_still_updates_the_database")]
    public async Task Handle_RecycleThrowsAfterFirstTarget_StillRemovesGoneTracks()
    {
        // Arrange
        GivenTwoTracks();
        _options.SetupGet(o => o.LibraryTokens).Returns([]);
        var first = $"{Folder}\\01.mp3";
        var second = $"{Folder}\\02.mp3";
        var confirmed = new[] { new DeletionTarget(first, EDeletionTargetKind.File, 1, 100), new DeletionTarget(second, EDeletionTargetKind.File, 1, 100) };
        _recycleBin.Setup(r => r.SendToRecycleBinAsync(second, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));
        _fileSystem.Setup(f => f.FileExists(second)).Returns(true);
        using var cts = new CancellationTokenSource();

        // Act
        var result = await CreateHandler().Handle(Request(confirmed), cts.Token);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(1, result.Value.RemovedTrackCount);
        Assert.Equal([second], result.Value.FailedFiles);
        _tracks.Verify(t => t.DeleteTracksAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 1 })), It.IsAny<RepositoryConnectionKind>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "cancellation_after_the_first_recycle_does_not_cancel_the_database_update")]
    public async Task Handle_CancelledAfterFirstTarget_UpdatesDatabaseWithUncancelledToken()
    {
        // Arrange
        GivenTwoTracks();
        _options.SetupGet(o => o.LibraryTokens).Returns([]);
        var confirmed = new[] { new DeletionTarget($"{Folder}\\01.mp3", EDeletionTargetKind.File, 1, 100), new DeletionTarget($"{Folder}\\02.mp3", EDeletionTargetKind.File, 1, 100) };
        using var cts = new CancellationTokenSource();
        _recycleBin.Setup(r => r.SendToRecycleBinAsync($"{Folder}\\01.mp3", It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                cts.Cancel();

                return Task.FromResult(new RecycleResult(true, 0, false));
            });

        // Act
        var result = await CreateHandler().Handle(Request(confirmed), cts.Token);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(2, result.Value.RemovedTrackCount);
        _tracks.Verify(t => t.DeleteTracksAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<RepositoryConnectionKind>(), CancellationToken.None), Times.Once);
    }

    [Fact(DisplayName = "plan_changed_since_confirmation_is_refused")]
    public async Task Handle_TargetsDifferFromConfirmed_IsRefusedAndNothingTouched()
    {
        // Arrange
        GivenTwoTracks();
        var stale = new DeletionTarget("D:\\Music\\Other", EDeletionTargetKind.Folder, 3, 300);

        // Act
        var result = await CreateHandler().Handle(Request(stale), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.delete.plan_changed");
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "confirmed_target_matching_ignores_path_case")]
    public async Task Handle_ConfirmedPathWithDifferentCase_IsAccepted()
    {
        // Arrange
        GivenTwoTracks();
        var confirmed = new DeletionTarget(Folder.ToUpperInvariant(), EDeletionTargetKind.Folder, 3, 300);

        // Act
        var result = await CreateHandler().Handle(Request(confirmed), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(Folder, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "delete_refused_when_a_track_is_playing_or_queued")]
    public async Task Handle_TrackOfAlbumPlaying_IsRefusedAndNothingTouched()
    {
        // Arrange
        GivenTwoTracks();
        _player.SetupGet(p => p.CurrentTrack).Returns(new TrackDto { Id = 1, AlbumId = 7 });

        // Act
        var result = await CreateHandler().Handle(Request(ConfirmedFolder), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.delete.in_playback");
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "delete_refused_when_a_target_has_no_recycle_bin")]
    public async Task Handle_VolumeWithoutRecycleBin_IsRefusedAndNothingTouched()
    {
        // Arrange
        GivenTwoTracks();
        _recycleBin.Setup(r => r.CanRecycle(It.IsAny<string>())).Returns(false);

        // Act
        var result = await CreateHandler().Handle(Request(ConfirmedFolder), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<ConflictError>().And.HaveErrorWithCode("album.delete.no_recycle_bin");
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "delete_unknown_album_returns_not_found")]
    public async Task Handle_UnknownAlbum_ReturnsNotFound()
    {
        // Arrange
        _albums.Setup(a => a.GetByIdAsync(9, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync((AlbumEntity?)null);

        // Act
        var result = await CreateHandler().Handle(new DeleteAlbumFilesRequest(9, [ConfirmedFolder]), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("album.not_found");
    }

    [Fact(DisplayName = "invalid_album_id_returns_validation_failure")]
    public async Task Validator_InvalidAlbumId_Fails()
    {
        // Arrange
        var validator = new DeleteAlbumFilesRequestValidator();

        // Act
        var result = await validator.ValidateAsync(new DeleteAlbumFilesRequest(0, [ConfirmedFolder]), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact(DisplayName = "empty_confirmed_targets_return_validation_failure")]
    public async Task Validator_NoConfirmedTarget_Fails()
    {
        // Arrange
        var validator = new DeleteAlbumFilesRequestValidator();

        // Act
        var result = await validator.ValidateAsync(new DeleteAlbumFilesRequest(7, []), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }
}