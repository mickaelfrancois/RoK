using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;
using Rok.Application.Tag;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Artists.Genre;

public class ArtistGenreEditServiceTests
{
    private const long ArtistId = 10;
    private const long AlbumId = 1;
    private const long OldGenreId = 20;
    private const long NewGenreId = 21;
    private const long OtherGenreId = 22;
    private const string FileA = @"C:\music\a.flac";
    private const string FileB = @"C:\music\b.flac";
    private const string FileC = @"C:\music\c.flac";
    private const string FileD = @"C:\music\d.flac";

    private static readonly DateTimeOffset FileDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Mock<IAlbumRepository> _albums = new();
    private readonly Mock<IArtistRepository> _artists = new();
    private readonly Mock<IGenreRepository> _genres = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IArtistGenreEditRepository> _editRepository = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IImport> _import = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly LibraryWriteGate _gate = new();
    private readonly List<string> _calls = [];
    private readonly ArtistGenreEditService _sut;

    public ArtistGenreEditServiceTests()
    {
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _artists.Setup(r => r.GetByIdAsync(ArtistId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => Artist);
        _genres.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => Genres);
        _tracks.Setup(r => r.GetByArtistIdAsync(ArtistId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => ArtistTracks);
        _albums.Setup(r => r.GetByIdAsync(AlbumId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => Album);
        _pending.Setup(r => r.CountByArtistAsync(ArtistId, It.IsAny<CancellationToken>())).ReturnsAsync(() => PendingCount);
        _pending.Setup(r => r.GetByArtistAsync(ArtistId, It.IsAny<CancellationToken>())).ReturnsAsync(() => PendingRows);
        _pending.Setup(r => r.DeleteOrphansAsync(It.IsAny<CancellationToken>())).ReturnsAsync(0);
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback<long, DateTime, long, CancellationToken>((id, _, _, _) =>
            {
                _calls.Add($"complete:{id}");

                if (PendingRows.RemoveAll(r => r.TrackId == id) > 0)
                    PendingCount--;
            })
            .Returns(Task.CompletedTask);
        _editRepository.Setup(r => r.ApplyAsync(It.IsAny<ArtistGenreDbChange>(), It.IsAny<CancellationToken>()))
            .Callback<ArtistGenreDbChange, CancellationToken>((change, _) =>
            {
                _calls.Add("apply");
                LastChange = change;
                GateWasHeldDuringApply = !_gate.TryEnter(out IDisposable? lease);
                lease?.Dispose();
            })
            .ReturnsAsync(() => new ArtistGenreApplied(LastChange!.NewGenreId ?? NewGenreId));
        SetupChecks(path => Check(path));
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<TagWriteRequest> requests, CancellationToken _) =>
            {
                _calls.Add($"write:{requests[0].FilePath}:{requests[0].Changes.Genre}");

                return (IReadOnlyList<TagWriteResult>)[Written(requests[0])];
            });

        TrackFileTagWriter fileWriter = new(_writer.Object, _player.Object, NullLogger<TrackFileTagWriter>.Instance);

        _sut = new ArtistGenreEditService(
            _artists.Object,
            _genres.Object,
            _tracks.Object,
            _editRepository.Object,
            _pending.Object,
            fileWriter,
            _import.Object,
            _gate,
            _options.Object,
            new PendingTagWriteResumer(_albums.Object, _pending.Object, fileWriter, NullLogger<PendingTagWriteResumer>.Instance),
            NullLogger<ArtistGenreEditService>.Instance);
    }

    private ArtistGenreDbChange? LastChange { get; set; }

    private bool GateWasHeldDuringApply { get; set; }

    private int PendingCount { get; set; }

    private List<PendingTagWrite> PendingRows { get; set; } = [];

    private ArtistEntity Artist { get; set; } = new() { Id = ArtistId, Name = "Artist", GenreId = OldGenreId, GenreName = "Rock" };

    private AlbumEntity Album { get; set; } = new() { Id = AlbumId, Name = "Album", ArtistId = ArtistId, ArtistName = "Artist", GenreId = NewGenreId, GenreName = "Jazz" };

    private List<GenreEntity> Genres { get; set; } =
    [
        new GenreEntity { Id = OldGenreId, Name = "Rock" },
        new GenreEntity { Id = NewGenreId, Name = "Jazz" },
        new GenreEntity { Id = OtherGenreId, Name = "Metal" }
    ];

    private List<TrackEntity> ArtistTracks { get; set; } =
    [
        new TrackEntity { Id = 100, AlbumId = AlbumId, ArtistId = ArtistId, GenreId = OldGenreId, GenreName = "Rock", MusicFile = FileA },
        new TrackEntity { Id = 101, AlbumId = AlbumId, ArtistId = ArtistId, GenreId = OldGenreId, GenreName = "Rock", MusicFile = FileB },
        new TrackEntity { Id = 102, AlbumId = AlbumId, ArtistId = ArtistId, GenreId = OtherGenreId, GenreName = "Metal", MusicFile = FileC }
    ];

    private static TrackEntity JazzTrack(long id, long? albumId, string file)
    {
        return new TrackEntity { Id = id, AlbumId = albumId, ArtistId = ArtistId, GenreId = NewGenreId, GenreName = "Jazz", ArtistName = "Artist", MusicFile = file };
    }

    private void GivenPending(List<TrackEntity> tracks, params PendingTagWrite[] rows)
    {
        ArtistTracks = tracks;
        PendingRows = [.. rows];
        PendingCount = rows.Length;
    }

    private static TagFieldValues Values(string genre = "Rock")
    {
        return new TagFieldValues("T", 1, null, "", null) { Album = "Album", Artist = "Artist", Genre = genre };
    }

    private static TagWriteCheck Check(string path, ETagWriteReason reason = ETagWriteReason.None, string genre = "Rock")
    {
        return new TagWriteCheck(path, reason, "Artist") { FileDateModified = FileDate, Size = 99, Current = Values(genre) };
    }

    private static TagWriteResult Written(TagWriteRequest request)
    {
        return new TagWriteResult(request.FilePath, ETagWriteOutcome.Succeeded, ETagWriteReason.None, FileDate, 100) { Values = Values(request.Changes.Genre ?? "Rock") };
    }

    private void SetupChecks(Func<string, TagWriteCheck> factory)
    {
        _writer.Setup(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> paths, CancellationToken _) => (IReadOnlyList<TagWriteCheck>)paths.Select(factory).ToList());
    }

    private void VerifyNothingChanged()
    {
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
        _editRepository.Verify(r => r.ApplyAsync(It.IsAny<ArtistGenreDbChange>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private Task<Result<AlbumTagWriteOutcome>> EditAsync(string genre = "Jazz")
    {
        return _sut.EditAsync(ArtistId, genre, null, CancellationToken.None);
    }

    [Fact(DisplayName = "edit_applies_db_before_files_and_writes_the_genre_in_each_moved_file")]
    public async Task EditAsync_ExistingGenre_AppliesDatabaseThenWritesAndCompletesEachFile()
    {
        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync("  jazz ");

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal(0, result.Value.AlbumId);
        Assert.Equal([ArtistId], result.Value.UpdatedArtistIds);
        Assert.Equal(["apply", @"write:C:\music\a.flac:Jazz", "complete:100", @"write:C:\music\b.flac:Jazz", "complete:101"], _calls);
        Assert.Equal(OldGenreId, LastChange!.OldGenreId);
        Assert.Equal(NewGenreId, LastChange.NewGenreId);
        Assert.Null(LastChange.NewGenreName);
        Assert.Equal([new PendingTagWrite(100, ETagWriteFields.Genre), new PendingTagWrite(101, ETagWriteFields.Genre)], LastChange.PendingWrites);
    }

    [Fact(DisplayName = "edit_holds_the_gate_while_applying_and_releases_it_after")]
    public async Task EditAsync_HoldsTheLibraryWriteGateWhileApplying()
    {
        // Act
        await EditAsync();

        // Assert
        Assert.True(GateWasHeldDuringApply);
        Assert.True(_gate.TryEnter(out IDisposable? lease));
        lease.Dispose();
    }

    [Fact(DisplayName = "edit_asks_the_repository_to_create_a_new_genre")]
    public async Task EditAsync_UnknownGenre_AsksTheRepositoryToCreateIt()
    {
        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync("Ambient");

        // Assert
        result.Should().BeSuccess();
        Assert.Null(LastChange!.NewGenreId);
        Assert.Equal("Ambient", LastChange.NewGenreName);
        _writer.Verify(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].Changes.Genre == "Ambient"), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact(DisplayName = "edit_does_not_rewrite_a_file_that_already_carries_the_genre")]
    public async Task EditAsync_FileAlreadyAtTheGenre_IsNotWritten()
    {
        // Arrange
        SetupChecks(path => path == FileA ? Check(path, genre: "jazz") : Check(path));

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal([new PendingTagWrite(101, ETagWriteFields.Genre)], LastChange!.PendingWrites);
        Assert.Equal(["apply", @"write:C:\music\b.flac:Jazz", "complete:101"], _calls);
    }

    [Fact(DisplayName = "a_write_incident_keeps_the_pending_row_and_lists_the_file")]
    public async Task EditAsync_OneFileFails_ReturnsPartialAndKeepsItsPendingRow()
    {
        // Arrange
        _writer.Setup(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].FilePath == FileA), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(FileA, ETagWriteOutcome.Skipped, ETagWriteReason.Locked, null, null)]);

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.State);
        ArtistRenameFailure failure = Assert.Single(result.Value.Failures);
        Assert.Equal(FileA, failure.FilePath);
        Assert.Equal(ETagWriteReason.Locked, failure.Reason);
        Assert.DoesNotContain("complete:100", _calls);
        Assert.Contains("complete:101", _calls);
    }

    [Fact(DisplayName = "a_database_failure_is_rolled_back_and_writes_no_file")]
    public async Task EditAsync_ApplyThrows_ReturnsFailedAndWritesNothing()
    {
        // Arrange
        _editRepository.Setup(r => r.ApplyAsync(It.IsAny<ArtistGenreDbChange>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Failed, result.Value.State);
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "edit_with_a_read_only_file_is_blocked_and_changes_nothing")]
    public async Task EditAsync_BlockingFile_WritesNothing()
    {
        // Arrange
        SetupChecks(path => path == FileB ? Check(path, ETagWriteReason.ReadOnly) : Check(path));

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Blocked, result.Value.State);
        Assert.Contains(result.Value.Blockers, b => b.Reason == EArtistRenameBlock.ReadOnly && b.FilePath == FileB);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_blocked_when_a_moved_track_is_playing")]
    public async Task EditAsync_PlayingTrack_IsBlocked()
    {
        // Arrange
        _player.SetupGet(p => p.CurrentTrack).Returns(new TrackDto { Id = 100, MusicFile = FileA });

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.State);
        Assert.Contains(result.Value.Blockers, b => b.Reason == EArtistRenameBlock.Playing);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_blocked_while_an_import_runs")]
    public async Task EditAsync_ImportInProgress_IsBlockedWithoutAnyWrite()
    {
        // Arrange
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.State);
        Assert.Contains(result.Value.Blockers, b => b.Reason == EArtistRenameBlock.ImportInProgress);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_blocked_when_the_write_gate_is_taken")]
    public async Task EditAsync_GateTaken_IsBlockedWithoutAnyWrite()
    {
        // Arrange
        Assert.True(_gate.TryEnter(out IDisposable? lease));

        // Act
        Result<AlbumTagWriteOutcome> result;

        using (lease)
        {
            result = await EditAsync();
        }

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.State);
        Assert.Contains(result.Value.Blockers, b => b.Reason == EArtistRenameBlock.ImportInProgress);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_refused_when_writing_tags_is_turned_off")]
    public async Task EditAsync_WriteTagsDisabled_Fails()
    {
        // Arrange
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("artist.genre.disabled");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_refused_when_the_artist_does_not_exist")]
    public async Task EditAsync_UnknownArtist_FailsWithNotFound()
    {
        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.EditAsync(999, "Jazz", null, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>();
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_refused_when_a_write_is_still_pending")]
    public async Task EditAsync_PendingWrites_Fails()
    {
        // Arrange
        PendingCount = 2;

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("artist.genre.pending");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_refused_when_a_rename_is_pending")]
    public async Task EditAsync_RenamePending_Fails()
    {
        // Arrange
        Artist.RenamePendingFrom = "Old Name";

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("artist.genre.rename_pending");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_refused_when_the_genre_has_the_same_key")]
    public async Task EditAsync_SameGenre_Fails()
    {
        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync(" rock ");

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("artist.genre.unchanged");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "edit_is_refused_when_a_new_genre_would_have_no_track")]
    public async Task EditAsync_NewGenreAndNoTrackAtTheOldGenre_Fails()
    {
        // Arrange
        ArtistTracks = [new TrackEntity { Id = 102, AlbumId = AlbumId, ArtistId = ArtistId, GenreId = OtherGenreId, GenreName = "Metal", MusicFile = FileC }];

        // Act
        Result<AlbumTagWriteOutcome> result = await EditAsync("Ambient");

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("artist.genre.unused");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "preview_counts_moved_and_kept_tracks_without_changing_anything")]
    public async Task PreviewAsync_ExistingGenre_ReturnsTheCounts()
    {
        // Act
        Result<ArtistGenreEditPreview> result = await _sut.PreviewAsync(ArtistId, "Jazz", CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("Rock", result.Value.OldGenre);
        Assert.Equal("Jazz", result.Value.NewGenre);
        Assert.False(result.Value.CreatesGenre);
        Assert.Equal(2, result.Value.GenreTrackCount);
        Assert.Equal(1, result.Value.GenreKeptCount);
        Assert.Equal(2, result.Value.FileCount);
        Assert.Empty(result.Value.Blockers);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "preview_lists_the_blockers_of_the_files")]
    public async Task PreviewAsync_BlockingFile_ListsTheBlocker()
    {
        // Arrange
        SetupChecks(path => Check(path, ETagWriteReason.ReadOnly));

        // Act
        Result<ArtistGenreEditPreview> result = await _sut.PreviewAsync(ArtistId, "Jazz", CancellationToken.None);

        // Assert
        Assert.Equal(2, result.Value.Blockers.Count);
    }

    [Fact(DisplayName = "resume_writes_again_the_genre_of_the_pending_files_and_releases_the_gate")]
    public async Task ResumeAsync_PendingGenre_WritesTheDatabaseGenreAndClearsTheRow()
    {
        // Arrange
        GivenPending([JazzTrack(100, AlbumId, FileA)], new PendingTagWrite(100, ETagWriteFields.Genre));

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal(0, result.Value.AlbumId);
        Assert.Contains(ArtistId, result.Value.UpdatedArtistIds);
        Assert.Equal([@"write:C:\music\a.flac:Jazz", "complete:100"], _calls);
        Assert.True(_gate.TryEnter(out IDisposable? lease));
        lease.Dispose();
    }

    [Fact(DisplayName = "resume_reports_partial_when_a_file_still_fails")]
    public async Task ResumeAsync_FileStillFails_ReturnsPartial()
    {
        // Arrange
        GivenPending([JazzTrack(100, AlbumId, FileA)], new PendingTagWrite(100, ETagWriteFields.Genre));
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(FileA, ETagWriteOutcome.Skipped, ETagWriteReason.Locked, null, null)]);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.State);
        Assert.Single(result.Value.Failures);
        Assert.DoesNotContain("complete:100", _calls);
    }

    [Fact(DisplayName = "resume_without_pending_album_completes_without_writing")]
    public async Task ResumeAsync_NothingPending_CompletesWithoutWriting()
    {
        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "resume_is_refused_when_writing_tags_is_turned_off")]
    public async Task ResumeAsync_WriteTagsDisabled_ReturnsTheError()
    {
        // Arrange
        GivenPending([JazzTrack(100, AlbumId, FileA)], new PendingTagWrite(100, ETagWriteFields.Genre));
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("artist.genre.disabled");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "resume_writes_a_track_without_album_of_the_artist_and_clears_its_row")]
    public async Task ResumeAsync_TrackWithoutAlbum_WritesTheGenreAndClearsTheRow()
    {
        // Arrange
        GivenPending([JazzTrack(103, null, FileD)], new PendingTagWrite(103, ETagWriteFields.Genre));

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal(0, result.Value.AlbumId);
        Assert.Contains(ArtistId, result.Value.UpdatedArtistIds);
        Assert.Equal([@"write:C:\music\d.flac:Jazz", "complete:103"], _calls);
        _albums.Verify(r => r.GetByIdAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "genre_change_is_accepted_after_the_resume_cleared_the_rows")]
    public async Task EditAsync_AfterTheResumeClearedTheRows_IsNoLongerRefusedAsPending()
    {
        // Arrange
        GivenPending([JazzTrack(103, null, FileD)], new PendingTagWrite(103, ETagWriteFields.Genre));
        Result<ArtistGenreEditPreview> before = await _sut.PreviewAsync(ArtistId, "Jazz", CancellationToken.None);

        // Act
        await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);
        Result<ArtistGenreEditPreview> after = await _sut.PreviewAsync(ArtistId, "Jazz", CancellationToken.None);

        // Assert
        before.Should().BeFailure().And.HaveErrorWithCode("artist.genre.pending");
        after.Should().BeSuccess();
    }

    [Fact(DisplayName = "resume_returns_blocked_when_the_import_holds_the_library")]
    public async Task ResumeAsync_ImportInProgress_ReturnsBlockedWithoutWriting()
    {
        // Arrange
        GivenPending([JazzTrack(103, null, FileD)], new PendingTagWrite(103, ETagWriteFields.Genre));
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Blocked, result.Value.State);
        Assert.Equal(EArtistRenameBlock.ImportInProgress, Assert.Single(result.Value.Blockers).Reason);
        Assert.Empty(_calls);
    }

    [Fact(DisplayName = "resume_without_pending_row_completes_even_during_an_import")]
    public async Task ResumeAsync_NothingPendingDuringAnImport_CompletesWithoutReadingTheRows()
    {
        // Arrange
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<AlbumTagWriteOutcome> result = await _sut.ResumeAsync(ArtistId, null, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.State);
        Assert.Equal([ArtistId], result.Value.UpdatedArtistIds);
        _pending.Verify(r => r.GetByArtistAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}