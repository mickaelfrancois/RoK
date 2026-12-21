using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;
using Rok.Application.Tag;

namespace Rok.ApplicationTests.Features.Genres.Requests;

public class GenreMergeRequestHandlerTests
{
    private const string MusicFile = @"C:\music\a.flac";

    private readonly Mock<IGenreRepository> _genres = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IPlaylistHeaderRepository> _playlists = new();
    private readonly Mock<IGenreMergeRepository> _mergeRepository = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly GenreMergeService _service;

    public GenreMergeRequestHandlerTests()
    {
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _options.SetupGet(o => o.AlbumsFilterByGenresId).Returns([]);
        _options.SetupGet(o => o.ArtistsFilterByGenresId).Returns([]);
        _options.SetupGet(o => o.TracksFilterByGenresId).Returns([]);
        _genres.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([new GenreEntity { Id = 1, Name = "Old" }, new GenreEntity { Id = 2, Name = "New" }]);
        _tracks.Setup(r => r.GetByGenreIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([new TrackEntity { Id = 5, AlbumId = 2, MusicFile = MusicFile }]);
        _playlists.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([]);
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _writer.Setup(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteCheck(MusicFile, ETagWriteReason.None, "Artist") { FileDateModified = DateTimeOffset.UnixEpoch, Size = 1, Current = new TagFieldValues("T", 1, null, "", null) { Genre = "Old" } }]);
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(MusicFile, ETagWriteOutcome.Succeeded, ETagWriteReason.None, DateTimeOffset.UnixEpoch, 1) { Values = new TagFieldValues("T", 1, null, "", null) { Genre = "New" } }]);

        _service = new GenreMergeService(
            _genres.Object,
            _tracks.Object,
            _playlists.Object,
            _mergeRepository.Object,
            _pending.Object,
            new TrackFileTagWriter(_writer.Object, Mock.Of<IPlayerService>(), NullLogger<TrackFileTagWriter>.Instance),
            Mock.Of<IImport>(),
            new LibraryWriteGate(),
            _options.Object,
            Mock.Of<ISettingsFile>(),
            NullLogger<GenreMergeService>.Instance);
    }

    [Fact(DisplayName = "genre_merge_handler_returns_the_outcome")]
    public async Task MergeHandler_Success_ReturnsTheOutcome()
    {
        // Arrange
        MergeGenresRequestHandler handler = new(_service);

        // Act
        Result<GenreMergeOutcome> result = await handler.Handle(new MergeGenresRequest(1, 2), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal(2, result.Value.TargetId);
        _mergeRepository.Verify(r => r.ApplyAsync(It.Is<GenreMergeDbChange>(c => c.SourceId == 1 && c.TargetId == 2), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "genre_merge_handler_returns_a_failure_result_for_an_unknown_genre")]
    public async Task MergeHandler_UnknownGenre_ReturnsFailure()
    {
        // Arrange
        MergeGenresRequestHandler handler = new(_service);

        // Act
        Result<GenreMergeOutcome> result = await handler.Handle(new MergeGenresRequest(99, 2), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>();
    }

    [Fact(DisplayName = "genre_merge_preview_handler_returns_the_preview")]
    public async Task PreviewHandler_Success_ReturnsThePreview()
    {
        // Arrange
        GetGenreMergePreviewRequestHandler handler = new(_service);

        // Act
        Result<GenreMergePreview> result = await handler.Handle(new GetGenreMergePreviewRequest(1, 2), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("Old", result.Value.SourceName);
        Assert.Equal("New", result.Value.TargetName);
        Assert.Equal(1, result.Value.FileCount);
        _mergeRepository.Verify(r => r.ApplyAsync(It.IsAny<GenreMergeDbChange>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "genre_merge_preview_handler_returns_a_failure_result_when_writing_is_off")]
    public async Task PreviewHandler_WriteTagsDisabled_ReturnsFailure()
    {
        // Arrange
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);
        GetGenreMergePreviewRequestHandler handler = new(_service);

        // Act
        Result<GenreMergePreview> result = await handler.Handle(new GetGenreMergePreviewRequest(1, 2), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.merge.disabled");
    }
}