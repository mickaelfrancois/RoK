using CleanArch.DevKit.Mediator.Results.Testing;
using Moq;
using Rok.Application.Errors;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class RelocateAlbumFolderRequestHandlerTests
{
    private readonly Mock<IAlbumRepository> _albums = new();
    private readonly Mock<IFileSystem> _fileSystem = new();

    private RelocateAlbumFolderRequestHandler CreateHandler() => new(_albums.Object, _fileSystem.Object);

    [Fact(DisplayName = "album_points_to_the_existing_folder")]
    public async Task Handle_ExistingFolder_UpdatesThePath()
    {
        // Arrange
        _fileSystem.Setup(f => f.DirectoryExists("D:\\Music\\New")).Returns(true);
        _albums.Setup(a => a.UpdateAlbumPathAsync(7, "D:\\Music\\New", It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);

        // Act
        var result = await CreateHandler().Handle(new RelocateAlbumFolderRequest(7, "D:\\Music\\New"), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        _albums.Verify(a => a.UpdateAlbumPathAsync(7, "D:\\Music\\New", It.IsAny<RepositoryConnectionKind>()), Times.Once);
    }

    [Fact(DisplayName = "missing_folder_is_refused_without_writing")]
    public async Task Handle_MissingFolder_Fails()
    {
        // Arrange
        _fileSystem.Setup(f => f.DirectoryExists(It.IsAny<string>())).Returns(false);

        // Act
        var result = await CreateHandler().Handle(new RelocateAlbumFolderRequest(7, "D:\\Music\\Gone"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("album.folder_not_found");
        _albums.Verify(a => a.UpdateAlbumPathAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "unknown_album_is_reported_as_not_found")]
    public async Task Handle_UnknownAlbum_IsNotFound()
    {
        // Arrange
        _fileSystem.Setup(f => f.DirectoryExists(It.IsAny<string>())).Returns(true);
        _albums.Setup(a => a.UpdateAlbumPathAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);

        // Act
        var result = await CreateHandler().Handle(new RelocateAlbumFolderRequest(7, "D:\\Music\\New"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("album.not_found");
    }

    [Theory(DisplayName = "invalid_request_is_rejected_by_the_validator")]
    [InlineData(0, "D:\\Music\\New")]
    [InlineData(7, "")]
    public async Task Validator_InvalidRequest_Fails(long albumId, string folder)
    {
        // Arrange
        var validator = new RelocateAlbumFolderRequestValidator();

        // Act
        ValidationResult result = await validator.ValidateAsync(new RelocateAlbumFolderRequest(albumId, folder), CancellationToken.None);

        // Assert
        Assert.False(result.IsValid);
    }
}