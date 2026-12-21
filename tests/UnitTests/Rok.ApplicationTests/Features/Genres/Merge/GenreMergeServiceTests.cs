using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Services;
using Rok.Application.Tag;
using Rok.Domain.Enums;
using Rok.Shared.Enums;

namespace Rok.ApplicationTests.Features.Genres.Merge;

public class GenreMergeServiceTests
{
    private const long SourceId = 20;
    private const long TargetId = 21;
    private const string SourceName = "Hip Hop";
    private const string TargetName = "Hip-Hop";
    private const string FileA = @"C:\music\a.flac";
    private const string FileB = @"C:\music\b.flac";
    private const string FileC = @"C:\music\c.flac";

    private static readonly DateTimeOffset FileDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Mock<IGenreRepository> _genres = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IPlaylistHeaderRepository> _playlists = new();
    private readonly Mock<IGenreMergeRepository> _mergeRepository = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IImport> _import = new();
    private readonly Mock<IAppOptions> _options = new();
    private readonly Mock<ISettingsFile> _settings = new();
    private readonly LibraryWriteGate _gate = new();
    private readonly List<string> _calls = [];
    private readonly List<long> _albumsFilter = [];
    private readonly List<long> _artistsFilter = [];
    private readonly List<long> _tracksFilter = [];
    private readonly GenreMergeService _sut;

    public GenreMergeServiceTests()
    {
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(true);
        _options.SetupGet(o => o.AlbumsFilterByGenresId).Returns(_albumsFilter);
        _options.SetupGet(o => o.ArtistsFilterByGenresId).Returns(_artistsFilter);
        _options.SetupGet(o => o.TracksFilterByGenresId).Returns(_tracksFilter);
        _genres.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => Genres);
        _tracks.Setup(r => r.GetByGenreIdAsync(SourceId, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => SourceTracks);
        _playlists.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(() => PlaylistList);
        _pending.Setup(r => r.CountByGenreAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => PendingCount);
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback<long, DateTime, long, CancellationToken>((id, _, _, _) => _calls.Add($"complete:{id}"))
            .Returns(Task.CompletedTask);
        _settings.Setup(s => s.SaveAsync(It.IsAny<IAppOptions>()))
            .Callback<IAppOptions>(_ => _calls.Add("save"))
            .Returns(Task.CompletedTask);
        _mergeRepository.Setup(r => r.ApplyAsync(It.IsAny<GenreMergeDbChange>(), It.IsAny<CancellationToken>()))
            .Callback<GenreMergeDbChange, CancellationToken>((change, _) =>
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

        _sut = new GenreMergeService(
            _genres.Object,
            _tracks.Object,
            _playlists.Object,
            _mergeRepository.Object,
            _pending.Object,
            new TrackFileTagWriter(_writer.Object, _player.Object, NullLogger<TrackFileTagWriter>.Instance),
            _import.Object,
            _gate,
            _options.Object,
            _settings.Object,
            NullLogger<GenreMergeService>.Instance);
    }

    private GenreMergeDbChange? LastChange { get; set; }

    private bool GateWasHeldDuringApply { get; set; }

    private int PendingCount { get; set; }

    private List<PlaylistHeaderEntity> PlaylistList { get; set; } = [];

    private List<GenreEntity> Genres { get; set; } =
    [
        new GenreEntity { Id = SourceId, Name = SourceName, TrackCount = 3, ArtistCount = 2 },
        new GenreEntity { Id = TargetId, Name = TargetName, TrackCount = 7 }
    ];

    private List<TrackEntity> SourceTracks { get; set; } =
    [
        new TrackEntity { Id = 100, AlbumId = 1, GenreId = SourceId, GenreName = SourceName, MusicFile = FileA },
        new TrackEntity { Id = 101, AlbumId = 1, GenreId = SourceId, GenreName = SourceName, MusicFile = FileB },
        new TrackEntity { Id = 102, AlbumId = 2, GenreId = SourceId, GenreName = SourceName, MusicFile = FileC }
    ];

    private static TagFieldValues Values(string? genre)
    {
        return new TagFieldValues("T", 1, null, "", null) { Album = "Album", Artist = "Artist", Genre = genre ?? string.Empty };
    }

    private static TagWriteCheck Check(string path, ETagWriteReason reason = ETagWriteReason.None, string? genre = SourceName)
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
        _mergeRepository.Verify(r => r.ApplyAsync(It.IsAny<GenreMergeDbChange>(), It.IsAny<CancellationToken>()), Times.Never);
        _settings.Verify(s => s.SaveAsync(It.IsAny<IAppOptions>()), Times.Never);
    }

    private Task<Result<GenreMergeOutcome>> MergeAsync(long sourceId = SourceId, long targetId = TargetId)
    {
        return _sut.MergeAsync(sourceId, targetId, null, CancellationToken.None);
    }

    [Fact(DisplayName = "merge_applies_db_before_files_and_writes_the_target_name_in_each_file")]
    public async Task MergeAsync_Nominal_AppliesDatabaseThenWritesAndCompletesEachFile()
    {
        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal(0, result.Value.Write.AlbumId);
        Assert.Equal(TargetId, result.Value.TargetId);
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
        Assert.Equal(SourceId, LastChange!.SourceId);
        Assert.Equal(TargetId, LastChange.TargetId);
        Assert.Equal(
            [new PendingTagWrite(100, ETagWriteFields.Genre), new PendingTagWrite(101, ETagWriteFields.Genre), new PendingTagWrite(102, ETagWriteFields.Genre)],
            LastChange.PendingWrites);
    }

    [Fact(DisplayName = "merge_holds_the_gate_while_applying_and_releases_it_after")]
    public async Task MergeAsync_HoldsTheLibraryWriteGateWhileApplying()
    {
        // Act
        await MergeAsync();

        // Assert
        Assert.True(GateWasHeldDuringApply);
        Assert.True(_gate.TryEnter(out IDisposable? lease));
        lease.Dispose();
    }

    [Fact(DisplayName = "merge_does_not_rewrite_a_file_whose_tag_carries_another_genre")]
    public async Task MergeAsync_InheritedGenreFile_IsNotRewritten()
    {
        // Arrange
        SetupChecks(path => path == FileC ? Check(path, genre: "Rap") : Check(path));

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Equal([100L, 101L], LastChange!.PendingWrites.Select(p => p.TrackId).ToArray());
        Assert.DoesNotContain(_calls, c => c.StartsWith("write:" + FileC));
    }

    [Fact(DisplayName = "merge_rewrites_a_file_whose_tag_could_not_be_read")]
    public async Task MergeAsync_UnreadableTag_IsRewritten()
    {
        // Arrange
        SetupChecks(path => path == FileC ? new TagWriteCheck(path, ETagWriteReason.None, null) { FileDateModified = FileDate, Size = 99 } : Check(path));

        // Act
        await MergeAsync();

        // Assert
        Assert.Equal([100L, 101L, 102L], LastChange!.PendingWrites.Select(p => p.TrackId).ToArray());
    }

    [Fact(DisplayName = "merge_rewrites_the_genre_criteria_of_smart_playlists_only")]
    public async Task MergeAsync_SmartPlaylists_AreRewrittenAndReported()
    {
        // Arrange
        PlaylistList =
        [
            new PlaylistHeaderEntity { Id = 1, Type = 0, GroupsJson = GenreNameFilterJson(SourceName) },
            new PlaylistHeaderEntity { Id = 2, Type = 0, GroupsJson = GenreNameFilterJson("Jazz") },
            new PlaylistHeaderEntity { Id = 3, Type = 1, GroupsJson = GenreNameFilterJson(SourceName) },
            new PlaylistHeaderEntity { Id = 4, Type = 0, GroupsJson = "not json" }
        ];

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal([1L], result.Value.ChangedPlaylistIds.ToArray());
        PlaylistCriteriaChange criteria = Assert.Single(LastChange!.Criteria);
        Assert.Equal(1, criteria.PlaylistId);
        Assert.Contains(TargetName, criteria.GroupsJson);
    }

    [Fact(DisplayName = "merge_remaps_the_three_saved_filters_in_place_then_saves_after_the_commit")]
    public async Task MergeAsync_SavedFilters_AreRemappedInPlaceAfterTheCommit()
    {
        // Arrange
        _albumsFilter.AddRange([SourceId, 5]);
        _artistsFilter.AddRange([SourceId, TargetId]);
        _tracksFilter.Add(SourceId);
        List<long> albumsInstance = _albumsFilter;

        // Act
        await MergeAsync();

        // Assert
        Assert.Same(albumsInstance, _options.Object.AlbumsFilterByGenresId);
        Assert.Equal([TargetId, 5L], _albumsFilter.ToArray());
        Assert.Equal([TargetId], _artistsFilter.ToArray());
        Assert.Equal([TargetId], _tracksFilter.ToArray());
        _settings.Verify(s => s.SaveAsync(_options.Object), Times.Once);
        Assert.True(_calls.IndexOf("apply") < _calls.IndexOf("save"));
    }

    [Fact(DisplayName = "merge_does_not_save_the_settings_when_no_filter_names_the_source")]
    public async Task MergeAsync_NoFilterOnTheSource_DoesNotSave()
    {
        // Arrange
        _albumsFilter.Add(5);

        // Act
        await MergeAsync();

        // Assert
        _settings.Verify(s => s.SaveAsync(It.IsAny<IAppOptions>()), Times.Never);
        Assert.Equal([5L], _albumsFilter.ToArray());
    }

    [Fact(DisplayName = "merge_leaves_the_saved_filters_and_the_settings_untouched_when_the_transaction_fails")]
    public async Task MergeAsync_ApplyThrows_KeepsFiltersAndSettings()
    {
        // Arrange
        _albumsFilter.Add(SourceId);
        _mergeRepository.Setup(r => r.ApplyAsync(It.IsAny<GenreMergeDbChange>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Failed, result.Value.Write.State);
        Assert.Equal([SourceId], _albumsFilter.ToArray());
        _settings.Verify(s => s.SaveAsync(It.IsAny<IAppOptions>()), Times.Never);
        _writer.Verify(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "merge_still_writes_the_files_when_the_settings_cannot_be_saved")]
    public async Task MergeAsync_SaveSettingsThrows_StillCompletes()
    {
        // Arrange
        _albumsFilter.Add(SourceId);
        _settings.Setup(s => s.SaveAsync(It.IsAny<IAppOptions>())).ThrowsAsync(new IOException("disk"));

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Completed, result.Value.Write.State);
        Assert.Contains(_calls, c => c.StartsWith("write:" + FileA));
    }

    [Fact(DisplayName = "merge_of_a_genre_with_itself_is_refused")]
    public async Task MergeAsync_SameGenre_Fails()
    {
        // Act
        Result<GenreMergeOutcome> result = await MergeAsync(SourceId, SourceId);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.merge.same_genre");
        VerifyNothingChanged();
    }

    [Theory(DisplayName = "merge_with_an_unknown_genre_is_not_found")]
    [InlineData(999, TargetId)]
    [InlineData(SourceId, 999)]
    public async Task MergeAsync_UnknownGenre_FailsWithNotFound(long sourceId, long targetId)
    {
        // Act
        Result<GenreMergeOutcome> result = await MergeAsync(sourceId, targetId);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>();
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "merge_is_refused_when_writing_tags_is_turned_off")]
    public async Task MergeAsync_WriteTagsDisabled_FailsWithoutTouchingAnything()
    {
        // Arrange
        _options.SetupGet(o => o.WriteTagsEnabled).Returns(false);

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.merge.disabled");
        VerifyNothingChanged();
        _writer.Verify(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "merge_is_refused_when_writes_are_still_pending_on_one_of_the_genres")]
    public async Task MergeAsync_PendingWrites_FailsWithoutChanges()
    {
        // Arrange
        PendingCount = 1;

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.merge.pending");
        _pending.Verify(r => r.CountByGenreAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Contains(SourceId) && ids.Contains(TargetId)), It.IsAny<CancellationToken>()), Times.Once);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "merge_with_a_read_only_file_is_blocked_and_changes_nothing")]
    public async Task MergeAsync_BlockingFile_WritesNothing()
    {
        // Arrange
        SetupChecks(path => path == FileB ? Check(path, ETagWriteReason.ReadOnly) : Check(path));

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.ReadOnly && b.FilePath == FileB);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "merge_is_blocked_when_a_track_of_the_genre_is_playing")]
    public async Task MergeAsync_PlayingTrack_IsBlocked()
    {
        // Arrange
        _player.SetupGet(p => p.CurrentTrack).Returns(new TrackDto { Id = 100, MusicFile = FileA });

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.Playing);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "merge_is_blocked_while_an_import_runs")]
    public async Task MergeAsync_ImportInProgress_IsBlockedWithoutAnyWrite()
    {
        // Arrange
        _import.SetupGet(i => i.UpdateInProgress).Returns(true);

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.ImportInProgress);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "merge_is_blocked_when_the_write_gate_is_taken")]
    public async Task MergeAsync_GateTaken_IsBlockedWithoutAnyWrite()
    {
        // Arrange
        Assert.True(_gate.TryEnter(out IDisposable? lease));

        // Act
        Result<GenreMergeOutcome> result;

        using (lease)
        {
            result = await MergeAsync();
        }

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Blockers, b => b.Reason == EArtistRenameBlock.ImportInProgress);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "a_merge_write_incident_keeps_the_pending_row_and_lists_the_file")]
    public async Task MergeAsync_OneFileFails_ReturnsPartialAndKeepsItsPendingRow()
    {
        // Arrange
        _writer.Setup(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].FilePath == FileA), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(FileA, ETagWriteOutcome.Skipped, ETagWriteReason.Locked, null, null)]);

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.Write.State);
        ArtistRenameFailure failure = Assert.Single(result.Value.Write.Failures);
        Assert.Equal(FileA, failure.FilePath);
        Assert.Equal(ETagWriteReason.Locked, failure.Reason);
        Assert.DoesNotContain("complete:100", _calls);
        Assert.Contains("complete:101", _calls);
        Assert.Contains("complete:102", _calls);
    }

    [Fact(DisplayName = "a_merge_pending_row_that_cannot_be_cleared_is_reported_as_a_failure")]
    public async Task MergeAsync_CompleteThrows_ReturnsPartial()
    {
        // Arrange
        _pending.Setup(r => r.CompleteAsync(100, It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        // Act
        Result<GenreMergeOutcome> result = await MergeAsync();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, result.Value.Write.State);
        Assert.Contains(result.Value.Write.Failures, f => f.FilePath == FileA);
    }

    [Fact(DisplayName = "merge_preview_counts_files_tracks_albums_artists_and_playlists")]
    public async Task PreviewAsync_CountsEverythingAndListsBlockers()
    {
        // Arrange
        SetupChecks(path => path == FileB ? Check(path, ETagWriteReason.ReadOnly) : path == FileC ? Check(path, genre: "Rap") : Check(path));
        PlaylistList =
        [
            new PlaylistHeaderEntity { Id = 1, Type = 0, GroupsJson = GenreNameFilterJson(SourceName) },
            new PlaylistHeaderEntity { Id = 2, Type = 0, GroupsJson = GenreNameFilterJson("Jazz") }
        ];

        // Act
        Result<GenreMergePreview> result = await _sut.PreviewAsync(SourceId, TargetId, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        GenreMergePreview preview = result.Value;
        Assert.Equal(SourceName, preview.SourceName);
        Assert.Equal(TargetName, preview.TargetName);
        Assert.Equal(1, preview.FileCount);
        Assert.Equal(3, preview.TrackCount);
        Assert.Equal(2, preview.AlbumCount);
        Assert.Equal(2, preview.ArtistCount);
        Assert.Equal(1, preview.SmartPlaylistCount);
        Assert.Contains(preview.Blockers, b => b.Reason == EArtistRenameBlock.ReadOnly && b.FilePath == FileB);
        VerifyNothingChanged();
    }

    [Fact(DisplayName = "merge_preview_of_a_genre_with_itself_fails")]
    public async Task PreviewAsync_SameGenre_Fails()
    {
        // Act
        Result<GenreMergePreview> result = await _sut.PreviewAsync(SourceId, SourceId, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("genre.merge.same_genre");
    }
}