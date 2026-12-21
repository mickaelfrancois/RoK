using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;
using Rok.Application.Tag;
using Rok.Domain.Enums;
using Rok.Shared.Enums;

namespace Rok.ApplicationTests.Features.Genres.Rename;

public class GenreRenameServiceTests
{
    private const long GenreId = 20;
    private const long OtherGenreId = 21;
    private const string OldName = "Hip Hop";
    private const string FileA = @"C:\music\a.flac";
    private const string FileB = @"C:\music\b.flac";
    private const string FileC = @"C:\music\c.flac";

    private static readonly DateTimeOffset FileDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Mock<IGenreRepository> _genres = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IPlaylistHeaderRepository> _playlists = new();
    private readonly Mock<IGenreRenameRepository> _renameRepository = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IImport> _import = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly LibraryWriteGate _gate = new();
    private readonly List<string> _calls = [];
    private readonly GenreRenameService _sut;

    public GenreRenameServiceTests()
    {
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _genres.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => Genres);
        _tracks.Setup(r => r.GetByGenreIdAsync(GenreId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => GenreTracks);
        _playlists.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => PlaylistList);
        _pending.Setup(r => r.CountByGenreAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => PendingCount);
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback<long, DateTime, long, CancellationToken>((id, _, _, _) => _calls.Add($"complete:{id}"))
            .Returns(Task.CompletedTask);
        _renameRepository.Setup(r => r.ApplyAsync(It.IsAny<GenreRenameDbChange>(), It.IsAny<CancellationToken>()))
            .Callback<GenreRenameDbChange, CancellationToken>((change, _) =>
            {
                _calls.Add("apply");
                LastChange = change;
                GateWasHeldDuringApply = !_gate.TryEnter(out IDisposable? lease);
                lease?.Dispose();
            })
            .Returns(Task.CompletedTask);
        SetupChecks(path => Check(path));
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<TagWriteRequest> requests, CancellationToken _) =>
            {
                _calls.Add($"write:{requests[0].FilePath}:{requests[0].Changes.Genre}");

                return (IReadOnlyList<TagWriteResult>)[Written(requests[0])];
            });

        _sut = new GenreRenameService(
            _genres.Object,
            _tracks.Object,
            _playlists.Object,
            _renameRepository.Object,
            _pending.Object,
            new TrackFileTagWriter(_writer.Object, _player.Object, NullLogger<TrackFileTagWriter>.Instance),
            _import.Object,
            _gate,
            _options.Object,
            NullLogger<GenreRenameService>.Instance);
    }

    private GenreRenameDbChange? LastChange { get; set; }

    private bool GateWasHeldDuringApply { get; set; }

    private int PendingCount { get; set; }

    private List<PlaylistHeaderEntity> PlaylistList { get; set; } = [];

    private List<GenreEntity> Genres { get; set; } =
    [
        new GenreEntity { Id = GenreId, Name = OldName, TrackCount = 3 },
        new GenreEntity { Id = OtherGenreId, Name = "Jazz", TrackCount = 7 }
    ];

    private List<TrackEntity> GenreTracks { get; set; } =
    [
        new TrackEntity { Id = 100, AlbumId = 1, GenreId = GenreId, GenreName = OldName, MusicFile = FileA },
        new TrackEntity { Id = 101, AlbumId = 1, GenreId = GenreId, GenreName = OldName, MusicFile = FileB },
        new TrackEntity { Id = 102, AlbumId = 2, GenreId = GenreId, GenreName = OldName, MusicFile = FileC }
    ];

    private static TagFieldValues Values(string? genre)
    {
        return new TagFieldValues("T", 1, null, "", null) { Album = "Album", Artist = "Artist", Genre = genre ?? string.Empty };
    }

    private static TagWriteCheck Check(string path, ETagWriteReason reason = ETagWriteReason.None, string? genre = OldName)
    {
        return new TagWriteCheck(path, reason, "Artist") { FileDateModified = FileDate, Size = 99, Current = Values(genre) };
    }

    private static TagWriteResult Written(TagWriteRequest request)
    {
        return new TagWriteResult(request.FilePath, ETagWriteOutcome.Succeeded, ETagWriteReason.None, FileDate, 100) { Values = Values(request.Changes.Genre) };
    }

    private static string GenreNameFilterJson(string value)
    {
        return "[{\"Filters\":[{\"Entity\":" + (int)SmartPlaylistEntity.Genres
            + ",\"Field\":" + (int)SmartPlaylistField.Name
            + ",\"Operator\":" + (int)SmartPlaylistOperator.Equals
            + ",\"Value\":\"" + value + "\"}]}]";
    }

    private void SetupChecks(Func<string, TagWriteCheck> factory)
    {
        _writer.Setup(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> paths, CancellationToken _) => (IReadOnlyList<TagWriteCheck>)paths.Select(factory).ToList());
    }

    private void VerifyNothingChanged()
    {
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
        _renameRepository.Verify(r => r.ApplyAsync(It.IsAny<GenreRenameDbChange>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private Task<Result<GenreRenameOutcome>> RenameAsync(string name = "Hip-Hop")
    {
        return _sut.RenameAsync(GenreId, name, null, CancellationToken.None);
    }

    [Fact(DisplayName = "rename_applies_db_before_files_and_writes_the_new_name_in_each_file")]
    public async Task RenameAsync_Nominal_AppliesDatabaseThenWritesAndCompletesEachFile()
    {
        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal(0, result.Value.Write.AlbumId);
        Assert.Equal(
            [
                "apply",
                @"write:C:\music\a.flac:Hip-Hop",
                "complete:100",
                @"write:C:\music\b.flac:Hip-Hop",
                "complete:101",
                @"write:C:\music\c.flac:Hip-Hop",
                "complete:102"
            ],
            _calls);
        Assert.Equal(GenreId, LastChange!.GenreId);
        Assert.Equal("Hip-Hop", LastChange.NewName);
        Assert.Equal(
            [new PendingTagWrite(100, ETagWriteFields.Genre), new PendingTagWrite(101, ETagWriteFields.Genre), new PendingTagWrite(102, ETagWriteFields.Genre)],
            LastChange.PendingWrites);
    }

    [Fact(DisplayName = "rename_holds_the_gate_while_applying_and_releases_it_after")]
    public async Task RenameAsync_HoldsTheLibraryWriteGateWhileApplying()
    {
        // Act
        await RenameAsync();

        // Assert
        Assert.True(GateWasHeldDuringApply);
        Assert.True(_gate.TryEnter(out IDisposable? lease));
        lease.Dispose();
    }

    [Fact(DisplayName = "rename_rewrites_files_for_a_case_only_change")]
    public async Task RenameAsync_CaseOnlyChange_RewritesTheFiles()
    {
        // Arrange
        Genres[0].Name = "hip hop";
        SetupChecks(path => Check(path, genre: "hip hop"));

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync("Hip Hop");

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal(3, LastChange!.PendingWrites.Count);
        _writer.Verify(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].Changes.Genre == "Hip Hop"), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact(DisplayName = "rename_normalizes_a_long_dash_before_writing")]
    public async Task RenameAsync_LongDash_IsNormalizedBeforeWriting()
    {
        // Act
        Result<GenreRenameOutcome> result = await RenameAsync("Hip\u2013Hop");

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal("Hip-Hop", LastChange!.NewName);
        _writer.Verify(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].Changes.Genre == "Hip-Hop"), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact(DisplayName = "rename_does_not_rewrite_a_file_whose_tag_carries_another_genre")]
    public async Task RenameAsync_InheritedGenreFile_IsNotRewritten()
    {
        // Arrange
        SetupChecks(path => path == FileC ? Check(path, genre: "Rap") : Check(path));

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal([100L, 101L], LastChange!.PendingWrites.Select(p => p.TrackId).ToArray());
        Assert.DoesNotContain(_calls, c => c.StartsWith("write:" + FileC));
    }

    [Fact(DisplayName = "rename_rewrites_a_file_whose_tag_could_not_be_read")]
    public async Task RenameAsync_UnreadableTag_IsRewritten()
    {
        // Arrange
        SetupChecks(path => path == FileC ? new TagWriteCheck(path, ETagWriteReason.None, null) { FileDateModified = FileDate, Size = 99 } : Check(path));

        // Act
        await RenameAsync();

        // Assert
        Assert.Equal([100L, 101L, 102L], LastChange!.PendingWrites.Select(p => p.TrackId).ToArray());
    }

    [Fact(DisplayName = "rename_rewrites_the_genre_criteria_of_smart_playlists_only")]
    public async Task RenameAsync_SmartPlaylists_AreRewrittenAndReported()
    {
        // Arrange
        PlaylistList =
        [
            new PlaylistHeaderEntity { Id = 1, Type = 0, GroupsJson = GenreNameFilterJson(OldName) },
            new PlaylistHeaderEntity { Id = 2, Type = 0, GroupsJson = GenreNameFilterJson("Jazz") },
            new PlaylistHeaderEntity { Id = 3, Type = 1, GroupsJson = GenreNameFilterJson(OldName) },
            new PlaylistHeaderEntity { Id = 4, Type = 0, GroupsJson = "not json" }
        ];

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal([1L], result.Value.ChangedPlaylistIds.ToArray());
        PlaylistCriteriaChange criteria = Assert.Single(LastChange!.Criteria);
        Assert.Equal(1, criteria.PlaylistId);
        Assert.Contains("Hip-Hop", criteria.GroupsJson);
    }

    [Fact(DisplayName = "rename_to_an_existing_name_returns_a_collision_and_writes_nothing")]
    public async Task RenameAsync_Collision_FailsWithConflict()
    {
        // Act
        Result<GenreRenameOutcome> result = await RenameAsync(" jazz ");

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.rename.collision");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "preview_reports_the_collision_with_the_existing_genre")]
    public async Task PreviewAsync_Collision_ReturnsTheExistingGenre()
    {
        // Act
        Result<GenreRenamePreview> result = await _sut.PreviewAsync(GenreId, "JAZZ", CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(new GenreRenameCollision(OtherGenreId, "Jazz", 7), result.Value.Collision);
        Assert.Equal(0, result.Value.FileCount);
        _writer.Verify(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "preview_counts_files_albums_and_tracks_and_lists_blockers")]
    public async Task PreviewAsync_CountsFilesAndAlbums_AndListsBlockers()
    {
        // Arrange
        SetupChecks(path => path == FileB ? Check(path, ETagWriteReason.ReadOnly) : path == FileC ? Check(path, genre: "Rap") : Check(path));

        // Act
        Result<GenreRenamePreview> result = await _sut.PreviewAsync(GenreId, "Hip-Hop", CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        GenreRenamePreview preview = result.Value;
        Assert.Equal(OldName, preview.OldName);
        Assert.Equal("Hip-Hop", preview.NewName);
        Assert.Equal(1, preview.FileCount);
        Assert.Equal(1, preview.AlbumCount);
        Assert.Equal(3, preview.TrackCount);
        Assert.Null(preview.Collision);
        Assert.Contains(preview.Blockers, b => b.Reason == EArtistRenameBlock.ReadOnly && b.FilePath == FileB);
        VerifyNothingChanged();
    }

    [Theory(DisplayName = "rename_refuses_an_unchanged_or_blank_name")]
    [InlineData(OldName, "genre.rename.unchanged")]
    [InlineData("   ", "genre.rename.invalid_name")]
    public async Task RenameAsync_UnchangedOrBlankName_Fails(string name, string code)
    {
        // Act
        Result<GenreRenameOutcome> result = await RenameAsync(name);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode(code);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "rename_of_an_unknown_genre_is_not_found")]
    public async Task RenameAsync_UnknownGenre_FailsWithNotFound()
    {
        // Act
        Result<GenreRenameOutcome> result = await _sut.RenameAsync(999, "X", null, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>();
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "rename_is_refused_when_writing_tags_is_turned_off")]
    public async Task RenameAsync_WriteTagsDisabled_FailsWithoutTouchingAnything()
    {
        // Arrange
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.rename.disabled");
        VerifyNothingChanged();
        _writer.Verify(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "rename_is_refused_when_writes_are_still_pending_on_the_genre")]
    public async Task RenameAsync_PendingWrites_FailsWithoutChanges()
    {
        // Arrange
        PendingCount = 2;

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.rename.pending");
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "rename_with_a_read_only_file_is_blocked_and_changes_nothing")]
    public async Task RenameAsync_BlockingFile_WritesNothing()
    {
        // Arrange
        SetupChecks(path => path == FileB ? Check(path, ETagWriteReason.ReadOnly) : Check(path));

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.ReadOnly && b.FilePath == FileB);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "rename_is_blocked_when_a_track_of_the_genre_is_playing")]
    public async Task RenameAsync_PlayingTrack_IsBlocked()
    {
        // Arrange
        _player.SetupGet(p => p.CurrentTrack).Returns(new TrackDto { Id = 100, MusicFile = FileA });

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.Playing);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "rename_is_blocked_while_an_import_runs")]
    public async Task RenameAsync_ImportInProgress_IsBlockedWithoutAnyWrite()
    {
        // Arrange
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.ImportInProgress);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "rename_is_blocked_when_the_write_gate_is_taken")]
    public async Task RenameAsync_GateTaken_IsBlockedWithoutAnyWrite()
    {
        // Arrange
        Assert.True(_gate.TryEnter(out IDisposable? lease));

        // Act
        Result<GenreRenameOutcome> result;

        using (lease)
        {
            result = await RenameAsync();
        }

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.ImportInProgress);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "a_write_incident_keeps_the_pending_row_and_lists_the_file")]
    public async Task RenameAsync_OneFileFails_ReturnsPartialAndKeepsItsPendingRow()
    {
        // Arrange
        _writer.Setup(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].FilePath == FileA), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(FileA, ETagWriteOutcome.Skipped, ETagWriteReason.Locked, null, null)]);

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.Write.State);
        ArtistRenameFailure failure = Assert.Single(result.Value.Write.Failures);
        Assert.Equal(FileA, failure.FilePath);
        Assert.Equal(ETagWriteReason.Locked, failure.Reason);
        Assert.DoesNotContain("complete:100", _calls);
        Assert.Contains("complete:101", _calls);
        Assert.Contains("complete:102", _calls);
    }

    [Fact(DisplayName = "a_database_failure_is_rolled_back_and_writes_no_file")]
    public async Task RenameAsync_ApplyThrows_ReturnsFailedAndWritesNothing()
    {
        // Arrange
        _renameRepository.Setup(r => r.ApplyAsync(It.IsAny<GenreRenameDbChange>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Failed, result.Value.Write.State);
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "a_pending_row_that_cannot_be_cleared_is_reported_as_a_failure")]
    public async Task RenameAsync_CompleteThrows_ReturnsPartial()
    {
        // Arrange
        _pending.Setup(r => r.CompleteAsync(100, It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        // Act
        Result<GenreRenameOutcome> result = await RenameAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Failures, f => f.FilePath == FileA);
    }
}