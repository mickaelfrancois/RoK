using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;
using Rok.Application.Tag;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Genres.Resume;

public class GenreTagWriteResumeServiceTests
{
    private const long GenreId = 20;
    private const long AlbumId = 1;
    private const long ArtistId = 10;
    private const string FileA = @"C:\music\a.flac";

    private static readonly DateTimeOffset FileDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Mock<IAlbumRepository> _albums = new();
    private readonly Mock<IArtistRepository> _artists = new();
    private readonly Mock<IGenreRepository> _genres = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IImport> _import = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly LibraryWriteGate _gate = new();
    private readonly List<string> _calls = [];
    private readonly GenreTagWriteResumeService _sut;

    public GenreTagWriteResumeServiceTests()
    {
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _albums.Setup(r => r.GetByIdAsync(AlbumId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => new AlbumEntity { Id = AlbumId, Name = "Album", ArtistId = ArtistId, ArtistName = "Artist", GenreId = GenreId, GenreName = "Hip-Hop" });
        _tracks.Setup(r => r.GetByGenreIdAsync(GenreId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => GenreTracks);
        _pending.Setup(r => r.CountByGenreAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => PendingRows.Count);
        _pending.Setup(r => r.GetByGenreAsync(GenreId, It.IsAny<CancellationToken>())).ReturnsAsync(() => PendingRows);
        _pending.Setup(r => r.DeleteOrphansAsync(It.IsAny<CancellationToken>())).ReturnsAsync(0);
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback<long, DateTime, long, CancellationToken>((id, _, _, _) => _calls.Add($"complete:{id}"))
            .Returns(Task.CompletedTask);
        _writer.Setup(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> paths, CancellationToken _) => (IReadOnlyList<TagWriteCheck>)paths.Select(Check).ToList());
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<TagWriteRequest> requests, CancellationToken _) =>
            {
                _calls.Add($"write:{requests[0].FilePath}:{requests[0].Changes.Genre}");

                return (IReadOnlyList<TagWriteResult>)[Written(requests[0])];
            });

        TrackFileTagWriter fileWriter = new(_writer.Object, _player.Object, NullLogger<TrackFileTagWriter>.Instance);
        PendingTagWriteResumer resumer = new(_albums.Object, _pending.Object, fileWriter, NullLogger<PendingTagWriteResumer>.Instance);

        _sut = new GenreTagWriteResumeService(_pending.Object, _tracks.Object, resumer, _import.Object, _gate, _options.Object);
    }

    private List<PendingTagWrite> PendingRows { get; set; } = [];

    private List<TrackEntity> GenreTracks { get; set; } =
    [
        new TrackEntity { Id = 100, AlbumId = AlbumId, ArtistId = ArtistId, GenreId = GenreId, GenreName = "Hip-Hop", ArtistName = "Artist", MusicFile = FileA }
    ];

    private static TagFieldValues Values(string genre)
    {
        return new TagFieldValues("T", 1, null, "", null) { Album = "Album", Artist = "Artist", Genre = genre };
    }

    private static TagWriteCheck Check(string path)
    {
        return new TagWriteCheck(path, ETagWriteReason.None, "Artist") { FileDateModified = FileDate, Size = 99, Current = Values("Hip Hop") };
    }

    private static TagWriteResult Written(TagWriteRequest request)
    {
        return new TagWriteResult(request.FilePath, ETagWriteOutcome.Succeeded, ETagWriteReason.None, FileDate, 100) { Values = Values(request.Changes.Genre ?? "Hip Hop") };
    }

    [Fact(DisplayName = "resume_writes_the_database_genre_name_and_clears_the_pending_row")]
    public async Task ResumeAsync_PendingGenre_WritesTheDatabaseNameAndCompletesTheRow()
    {
        // Arrange
        PendingRows = [new PendingTagWrite(100, ETagWriteFields.Genre)];

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal(0, result.Value.AlbumId);
        Assert.Contains(ArtistId, result.Value.UpdatedArtistIds);
        Assert.Equal([@"write:C:\music\a.flac:Hip-Hop", "complete:100"], _calls);
        Assert.True(_gate.TryEnter(out IDisposable? lease));
        lease.Dispose();
    }

    [Fact(DisplayName = "resume_reports_partial_and_keeps_the_row_when_a_file_still_fails")]
    public async Task ResumeAsync_FileStillFails_ReturnsPartialAndKeepsTheRow()
    {
        // Arrange
        PendingRows = [new PendingTagWrite(100, ETagWriteFields.Genre)];
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(FileA, ETagWriteOutcome.Skipped, ETagWriteReason.Locked, null, null)]);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.State);
        Assert.Single(result.Value.Failures);
        Assert.DoesNotContain("complete:100", _calls);
    }

    [Fact(DisplayName = "resume_without_pending_album_completes_without_writing")]
    public async Task ResumeAsync_NothingPending_CompletesWithoutWriting()
    {
        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "resume_is_refused_when_writing_tags_is_turned_off")]
    public async Task ResumeAsync_WriteTagsDisabled_ReturnsTheError()
    {
        // Arrange
        PendingRows = [new PendingTagWrite(100, ETagWriteFields.Genre)];
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.resume.disabled");
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "resume_returns_the_blocked_state_when_the_import_holds_the_library")]
    public async Task ResumeAsync_ImportInProgress_ReturnsBlocked()
    {
        // Arrange
        PendingRows = [new PendingTagWrite(100, ETagWriteFields.Genre)];
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.State);
        Assert.Equal(EArtistRenameBlock.ImportInProgress, Assert.Single(result.Value.Blockers).Reason);
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "resume_writes_a_track_without_album_of_the_genre_and_clears_its_row")]
    public async Task ResumeAsync_TrackWithoutAlbum_WritesTheGenreAndClearsTheRow()
    {
        // Arrange
        GenreTracks = [new TrackEntity { Id = 103, AlbumId = null, ArtistId = ArtistId, GenreId = GenreId, GenreName = "Hip-Hop", ArtistName = "Artist", MusicFile = FileA }];
        PendingRows = [new PendingTagWrite(103, ETagWriteFields.Genre)];

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal(0, result.Value.AlbumId);
        Assert.Equal([@"write:C:\music\a.flac:Hip-Hop", "complete:103"], _calls);
        _albums.Verify(r => r.GetByIdAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "resume_without_pending_row_completes_even_during_an_import")]
    public async Task ResumeAsync_NothingPendingDuringAnImport_CompletesWithoutReadingTheRows()
    {
        // Arrange
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(GenreId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        _pending.Verify(r => r.GetByGenreAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}