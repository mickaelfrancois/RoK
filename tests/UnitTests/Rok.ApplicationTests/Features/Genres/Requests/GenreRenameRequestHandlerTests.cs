using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;
using Rok.Application.Tag;

namespace Rok.ApplicationTests.Features.Genres.Requests;

public class GenreRenameRequestHandlerTests
{
    private const string MusicFile = @"C:\music\a.flac";

    private readonly Mock<IGenreRepository> _genres = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IPlaylistHeaderRepository> _playlists = new();
    private readonly Mock<IGenreRenameRepository> _renameRepository = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly GenreRenameService _service;

    public GenreRenameRequestHandlerTests()
    {
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _genres.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([new GenreEntity { Id = 1, Name = "Old" }]);
        _tracks.Setup(r => r.GetByGenreIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([new TrackEntity { Id = 5, AlbumId = 2, MusicFile = MusicFile }]);
        _playlists.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([]);
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _writer.Setup(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteCheck(MusicFile, ETagWriteReason.None, "Artist") { FileDateModified = DateTimeOffset.UnixEpoch, Size = 1, Current = new TagFieldValues("T", 1, null, "", null) { Genre = "Old" } }]);
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(MusicFile, ETagWriteOutcome.Succeeded, ETagWriteReason.None, DateTimeOffset.UnixEpoch, 1) { Values = new TagFieldValues("T", 1, null, "", null) { Genre = "New" } }]);

        _service = new GenreRenameService(
            _genres.Object,
            _tracks.Object,
            _playlists.Object,
            _renameRepository.Object,
            _pending.Object,
            new TrackFileTagWriter(_writer.Object, Mock.Of<IPlayerService>(), NullLogger<TrackFileTagWriter>.Instance),
            Mock.Of<IImport>(),
            new LibraryWriteGate(),
            _options.Object,
            NullLogger<GenreRenameService>.Instance);
    }

    [Fact(DisplayName = "genre_rename_handler_returns_the_outcome")]
    public async Task RenameHandler_Success_ReturnsTheOutcome()
    {
        // Arrange
        RenameGenreRequestHandler handler = new(_service);

        // Act
        Result<GenreRenameOutcome> result = await handler.Handle(new RenameGenreRequest(1, "New"), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        _renameRepository.Verify(r => r.ApplyAsync(It.Is<GenreRenameDbChange>(c => c.GenreId == 1 && c.NewName == "New"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "genre_rename_handler_returns_a_failure_result_for_an_unknown_genre")]
    public async Task RenameHandler_UnknownGenre_ReturnsFailure()
    {
        // Arrange
        RenameGenreRequestHandler handler = new(_service);

        // Act
        Result<GenreRenameOutcome> result = await handler.Handle(new RenameGenreRequest(99, "New"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>();
    }

    [Fact(DisplayName = "genre_rename_preview_handler_returns_the_preview")]
    public async Task PreviewHandler_Success_ReturnsThePreview()
    {
        // Arrange
        GetGenreRenamePreviewRequestHandler handler = new(_service);

        // Act
        Result<GenreRenamePreview> result = await handler.Handle(new GetGenreRenamePreviewRequest(1, "New"), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("Old", result.Value.OldName);
        Assert.Equal("New", result.Value.NewName);
        Assert.Equal(1, result.Value.FileCount);
        _renameRepository.Verify(r => r.ApplyAsync(It.IsAny<GenreRenameDbChange>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "genre_rename_preview_handler_returns_a_failure_result_when_writing_is_off")]
    public async Task PreviewHandler_WriteTagsDisabled_ReturnsFailure()
    {
        // Arrange
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);
        GetGenreRenamePreviewRequestHandler handler = new(_service);

        // Act
        Result<GenreRenamePreview> result = await handler.Handle(new GetGenreRenamePreviewRequest(1, "New"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.rename.disabled");
    }
}