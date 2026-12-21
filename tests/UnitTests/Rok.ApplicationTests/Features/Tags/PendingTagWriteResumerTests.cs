using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Tag;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Tags;

public class PendingTagWriteResumerTests
{
    private const long AlbumA = 1;
    private const long AlbumB = 2;
    private const long ArtistA = 10;
    private const long ArtistB = 11;
    private const string FileA = @"C:\music\a.flac";
    private const string FileB = @"C:\music\b.flac";
    private const string FileC = @"C:\music\c.flac";

    private static readonly DateTimeOffset FileDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Mock<IAlbumRepository> _albums = new();
    private readonly Mock<IPendingTagWriteRepository> _pending = new();
    private readonly Mock<ITagWriter> _writer = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly List<string> _calls = [];
    private readonly List<TagWriteRequest> _requests = [];
    private readonly PendingTagWriteResumer _sut;

    public PendingTagWriteResumerTests()
    {
        _albums.Setup(r => r.GetByIdAsync(AlbumA, It.IsAny<RepositoryConnectionKind>()))
            .Callback<long, RepositoryConnectionKind>((_, _) => _calls.Add("album:1"))
            .ReturnsAsync(new AlbumEntity { Id = AlbumA, Name = "Album A", ArtistId = ArtistA, Year = 2005, IsCompilation = true });
        _albums.Setup(r => r.GetByIdAsync(AlbumB, It.IsAny<RepositoryConnectionKind>()))
            .Callback<long, RepositoryConnectionKind>((_, _) => _calls.Add("album:2"))
            .ReturnsAsync(new AlbumEntity { Id = AlbumB, Name = "Album B", ArtistId = ArtistB, Year = 2010 });
        _pending.Setup(r => r.CompleteAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback<long, DateTime, long, CancellationToken>((id, _, _, _) => _calls.Add($"complete:{id}"))
            .Returns(Task.CompletedTask);
        SetupChecks(path => Check(path));
        _writer.Setup(w => w.WriteAsync(It.IsAny<IReadOnlyList<TagWriteRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<TagWriteRequest> requests, CancellationToken _) =>
            {
                _requests.Add(requests[0]);
                _calls.Add($"write:{requests[0].FilePath}");

                return (IReadOnlyList<TagWriteResult>)[Written(requests[0])];
            });

        TrackFileTagWriter fileWriter = new(_writer.Object, _player.Object, NullLogger<TrackFileTagWriter>.Instance);

        _sut = new PendingTagWriteResumer(_albums.Object, _pending.Object, fileWriter, NullLogger<PendingTagWriteResumer>.Instance);
    }

    private static TagFieldValues Values(string album = "Old album", string artist = "Old artist", int? year = 1999, string genre = "Old genre")
    {
        return new TagFieldValues("T", 1, null, "", null) { Album = album, Artist = artist, Year = year, Genre = genre };
    }

    private static TagWriteCheck Check(string path, ETagWriteReason reason = ETagWriteReason.None, TagFieldValues? current = null)
    {
        return new TagWriteCheck(path, reason, "Old artist") { FileDateModified = FileDate, Size = 99, Current = current ?? Values() };
    }

    private static TagWriteResult Written(TagWriteRequest request)
    {
        TagChanges changes = request.Changes;
        TagFieldValues values = Values(changes.Album ?? "Old album", changes.Artist ?? "Old artist", changes.Year ?? 1999, changes.Genre ?? "Old genre")
            with
        { Disc = changes.Disc, IsCompilation = changes.IsCompilation ?? false };

        return new TagWriteResult(request.FilePath, ETagWriteOutcome.Succeeded, ETagWriteReason.None, FileDate, 100) { Values = values };
    }

    private static TrackEntity Track(long id, long? albumId, long? artistId, string file, int? disc = null)
    {
        return new TrackEntity { Id = id, AlbumId = albumId, ArtistId = artistId, ArtistName = "Track artist", GenreName = "Track genre", MusicFile = file, Disc = disc };
    }

    private void SetupChecks(Func<string, TagWriteCheck> factory)
    {
        _writer.Setup(w => w.CheckAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> paths, CancellationToken _) => (IReadOnlyList<TagWriteCheck>)paths.Select(factory).ToList());
    }

    private Task<AlbumTagWriteOutcome> ResumeAsync(List<TrackEntity> tracks, params PendingTagWrite[] rows)
    {
        return _sut.ResumeAsync(tracks, rows, null, CancellationToken.None);
    }

    [Fact(DisplayName = "resumer_writes_album_tracks_with_the_album_values")]
    public async Task ResumeAsync_AlbumTrack_WritesAlbumValuesFromAlbumAndOthersFromTrack()
    {
        // Arrange
        List<TrackEntity> tracks = [Track(100, AlbumA, ArtistA, FileA, disc: 2)];
        ETagWriteFields fields = ETagWriteFields.Album | ETagWriteFields.Artist | ETagWriteFields.Year | ETagWriteFields.Genre | ETagWriteFields.Disc | ETagWriteFields.Compilation;

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, fields));

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.State);
        TagChanges changes = Assert.Single(_requests).Changes;
        Assert.Equal("Album A", changes.Album);
        Assert.Equal(2005, changes.Year);
        Assert.True(changes.IsCompilation);
        Assert.Equal("Track artist", changes.Artist);
        Assert.Equal("Track genre", changes.Genre);
        Assert.Equal(2, changes.Disc);
        Assert.Contains("complete:100", _calls);
    }

    [Fact(DisplayName = "resumer_writes_a_track_without_album_and_clears_its_row")]
    public async Task ResumeAsync_TrackWithoutAlbum_WritesTheGenreAndClearsTheRow()
    {
        // Arrange
        List<TrackEntity> tracks = [Track(100, null, ArtistA, FileA)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Genre));

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.State);
        Assert.Equal("Track genre", Assert.Single(_requests).Changes.Genre);
        Assert.Equal([$"write:{FileA}", "complete:100"], _calls);
        _albums.Verify(r => r.GetByIdAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "resumer_ignores_album_fields_on_a_track_without_album")]
    public async Task ResumeAsync_TrackWithoutAlbumAndOnlyAlbumFields_ClearsTheRowWithoutWriting()
    {
        // Arrange
        List<TrackEntity> tracks = [Track(100, null, ArtistA, FileA)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Album | ETagWriteFields.Year | ETagWriteFields.Compilation));

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.State);
        Assert.Empty(_requests);
        Assert.Equal(["complete:100"], _calls);
    }

    [Fact(DisplayName = "resumer_writes_only_the_genre_of_a_track_without_album_when_album_and_genre_are_pending")]
    public async Task ResumeAsync_TrackWithoutAlbumAndAlbumPlusGenre_WritesOnlyTheGenre()
    {
        // Arrange
        List<TrackEntity> tracks = [Track(100, null, ArtistA, FileA)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Album | ETagWriteFields.Genre));

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.State);
        TagChanges changes = Assert.Single(_requests).Changes;
        Assert.Equal("Track genre", changes.Genre);
        Assert.Null(changes.Album);
        Assert.Contains("complete:100", _calls);
    }

    [Fact(DisplayName = "resumer_skips_a_blocked_album_and_writes_the_others")]
    public async Task ResumeAsync_OneAlbumBlocked_WritesTheOtherAlbumAndReportsBlocked()
    {
        // Arrange
        SetupChecks(path => path == FileA ? Check(path, ETagWriteReason.ReadOnly) : Check(path));
        List<TrackEntity> tracks = [Track(100, AlbumA, ArtistA, FileA), Track(101, AlbumB, ArtistB, FileB)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Genre), new PendingTagWrite(101, ETagWriteFields.Genre));

        // Assert
        Assert.Equal(EArtistRenameState.Blocked, outcome.State);
        ArtistRenameBlocker blocker = Assert.Single(outcome.Blockers);
        Assert.Equal(FileA, blocker.FilePath);
        Assert.Equal(EArtistRenameBlock.ReadOnly, blocker.Reason);
        Assert.Equal([$"write:{FileB}", "complete:101"], _calls.Where(c => c.StartsWith("write") || c.StartsWith("complete")));
    }

    [Fact(DisplayName = "resumer_only_validates_a_file_already_written")]
    public async Task ResumeAsync_FileAlreadyCarriesTheValue_ClearsTheRowWithoutWriting()
    {
        // Arrange
        SetupChecks(path => Check(path, current: Values(genre: "Track genre")));
        List<TrackEntity> tracks = [Track(100, AlbumA, ArtistA, FileA)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Genre));

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.State);
        Assert.Empty(_requests);
        Assert.Contains("complete:100", _calls);
    }

    [Fact(DisplayName = "resumer_reports_partial_and_keeps_the_row_when_a_file_fails")]
    public async Task ResumeAsync_FileWriteFails_ReportsPartialAndKeepsTheRow()
    {
        // Arrange
        _writer.Setup(w => w.WriteAsync(It.Is<IReadOnlyList<TagWriteRequest>>(r => r[0].FilePath == FileA), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TagWriteResult(FileA, ETagWriteOutcome.Skipped, ETagWriteReason.Locked, null, null)]);
        List<TrackEntity> tracks = [Track(100, AlbumA, ArtistA, FileA), Track(101, AlbumA, ArtistA, FileB)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Genre), new PendingTagWrite(101, ETagWriteFields.Genre));

        // Assert
        Assert.Equal(EArtistRenameState.Partial, outcome.State);
        ArtistRenameFailure failure = Assert.Single(outcome.Failures);
        Assert.Equal(FileA, failure.FilePath);
        Assert.Equal(ETagWriteReason.Locked, failure.Reason);
        Assert.DoesNotContain("complete:100", _calls);
        Assert.Contains("complete:101", _calls);
    }

    [Fact(DisplayName = "resumer_reports_the_artists_of_the_resumed_tracks")]
    public async Task ResumeAsync_AlbumAndAlbumlessGroups_ReportsDistinctArtists()
    {
        // Arrange
        List<TrackEntity> tracks =
        [
            Track(100, AlbumA, 99, FileA),
            Track(101, null, ArtistB, FileB),
            Track(102, null, ArtistB, FileC)
        ];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(
            tracks,
            new PendingTagWrite(100, ETagWriteFields.Genre),
            new PendingTagWrite(101, ETagWriteFields.Genre),
            new PendingTagWrite(102, ETagWriteFields.Genre));

        // Assert
        Assert.Equal([ArtistA, ArtistB], outcome.UpdatedArtistIds);
    }

    [Fact(DisplayName = "resumer_ignores_candidates_without_a_pending_row")]
    public async Task ResumeAsync_CandidateWithoutRow_IsLeftUntouched()
    {
        // Arrange
        List<TrackEntity> tracks = [Track(100, AlbumA, ArtistA, FileA), Track(101, AlbumA, ArtistA, FileB)];

        // Act
        AlbumTagWriteOutcome outcome = await ResumeAsync(tracks, new PendingTagWrite(100, ETagWriteFields.Genre));

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.State);
        Assert.Equal(FileA, Assert.Single(_requests).FilePath);
        Assert.DoesNotContain("complete:101", _calls);
    }
}