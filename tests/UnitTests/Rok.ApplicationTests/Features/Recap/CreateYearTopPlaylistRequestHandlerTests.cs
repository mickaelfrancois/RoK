using System.Data;
using CleanArch.DevKit.Mediator.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces.Repositories;
using Rok.Shared.Enums;

namespace Rok.ApplicationTests.Features.Recap;

public class CreateYearTopPlaylistRequestHandlerTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<ITrackRepository> _tracks = new();
    private readonly Mock<IPlaylistHeaderRepository> _headers = new();
    private readonly Mock<IPlaylistTrackRepository> _playlistTracks = new();
    private readonly Mock<IDbConnection> _connection = new();
    private readonly Mock<IDbTransaction> _transaction = new();
    private readonly List<PlaylistTrackEntity> _added = [];
    private PlaylistHeaderEntity? _header;

    public CreateYearTopPlaylistRequestHandlerTests()
    {
        _connection.Setup(c => c.BeginTransaction()).Returns(_transaction.Object);
        _headers.Setup(h => h.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([]);
        _headers.Setup(h => h.UpdateAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        _headers
            .Setup(h => h.AddAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>()))
            .Callback<PlaylistHeaderEntity, RepositoryConnectionKind>((entity, _) => _header = entity)
            .ReturnsAsync(42);
        _playlistTracks
            .Setup(r => r.AddAsync(It.IsAny<PlaylistTrackEntity>(), It.IsAny<RepositoryConnectionKind>()))
            .Callback<PlaylistTrackEntity, RepositoryConnectionKind>((entity, _) => _added.Add(entity))
            .ReturnsAsync(1);
    }

    private CreateYearTopPlaylistRequestHandler CreateHandler()
        => new(_mediator, _tracks.Object, _headers.Object, _playlistTracks.Object, _connection.Object, new FakeTimeProvider(), NullLogger<CreateYearTopPlaylistRequestHandler>.Instance);

    private void SetupTop(IReadOnlyList<long> trackIds)
    {
        _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>().Returns(Result<YearRecapDto>.Ok(new YearRecapDto { Year = 2026, TopTrackIds = trackIds }));
    }

    private void SetupExistingTracks(IEnumerable<long> trackIds)
    {
        foreach (long id in trackIds)
        {
            _tracks.Setup(t => t.GetByIdAsync(id, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(new TrackEntity { Id = id, Duration = 200 });
        }
    }

    [Fact(DisplayName = "top_of_100_ids_creates_a_100_track_playlist_in_the_top_order")]
    public async Task Handle_HundredTopIds_CreatesPlaylistInTopOrder()
    {
        // Arrange
        List<long> ids = Enumerable.Range(1, 100).Select(i => (long)(1000 - i)).ToList();
        SetupTop(ids);
        SetupExistingTracks(ids);

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(42, result.Value.PlaylistId);
        Assert.False(result.Value.WasUpdated);
        Assert.Equal(ids, _added.Select(t => t.TrackId).ToList());
        Assert.Equal(Enumerable.Range(0, 100), _added.Select(t => t.Position));
        Assert.All(_added, t => Assert.Equal(42, t.PlaylistId));
        Assert.NotNull(_header);
        Assert.Equal("Top 2026", _header.Name);
        Assert.Equal((int)PlaylistType.Classic, _header.Type);
        Assert.Equal(100, _header.TrackCount);
        Assert.Equal(20000, _header.Duration);
        _transaction.Verify(t => t.Commit(), Times.Once);
    }

    [Fact(DisplayName = "existing_playlist_of_the_same_name_is_updated_without_a_duplicate")]
    public async Task Handle_PlaylistOfSameNameExists_ReplacesItsTracksInsteadOfCreatingAnother()
    {
        // Arrange
        List<long> ids = [10, 20, 30];
        SetupTop(ids);
        SetupExistingTracks(ids);
        PlaylistHeaderEntity existing = new() { Id = 7, Name = "  top 2026 ", Type = (int)PlaylistType.Classic, TrackCount = 99, Duration = 1 };
        _headers.Setup(h => h.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([existing]);

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(7, result.Value.PlaylistId);
        Assert.True(result.Value.WasUpdated);
        _headers.Verify(h => h.AddAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
        _headers.Verify(h => h.UpdateAsync(existing, It.IsAny<RepositoryConnectionKind>()), Times.Once);
        _playlistTracks.Verify(r => r.DeleteAsync(7, It.IsAny<RepositoryConnectionKind>()), Times.Once);
        Assert.Equal(ids, _added.Select(t => t.TrackId).ToList());
        Assert.All(_added, t => Assert.Equal(7, t.PlaylistId));
        _transaction.Verify(t => t.Commit(), Times.Once);
    }

    [Fact(DisplayName = "updating_the_playlist_recomputes_its_track_count_and_duration")]
    public async Task Handle_PlaylistOfSameNameExists_RecomputesCounters()
    {
        // Arrange
        List<long> ids = [10, 20, 30];
        SetupTop(ids);
        SetupExistingTracks(ids);
        PlaylistHeaderEntity existing = new() { Id = 7, Name = "Top 2026", Type = (int)PlaylistType.Classic, TrackCount = 99, Duration = 1 };
        _headers.Setup(h => h.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([existing]);

        // Act
        await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        Assert.Equal(3, existing.TrackCount);
        Assert.Equal(600, existing.Duration);
    }

    [Fact(DisplayName = "smart_playlist_of_the_same_name_is_left_alone_and_a_new_playlist_is_created")]
    public async Task Handle_SmartPlaylistOfSameName_CreatesANewPlaylist()
    {
        // Arrange
        SetupTop([1]);
        SetupExistingTracks([1]);
        PlaylistHeaderEntity smart = new() { Id = 7, Name = "Top 2026", Type = (int)PlaylistType.Smart };
        _headers.Setup(h => h.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync([smart]);

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        Assert.Equal(42, result.Value.PlaylistId);
        Assert.False(result.Value.WasUpdated);
        _headers.Verify(h => h.UpdateAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "deleted_tracks_are_skipped_and_the_rest_keeps_its_order_and_contiguous_positions")]
    public async Task Handle_ThreeDeletedTracks_CreatesPlaylistOfTheRemaining()
    {
        // Arrange
        List<long> ids = Enumerable.Range(1, 100).Select(i => (long)i).ToList();
        long[] deleted = [2, 50, 100];
        List<long> remaining = ids.Except(deleted).ToList();
        SetupTop(ids);
        SetupExistingTracks(remaining);

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(97, _added.Count);
        Assert.Equal(remaining, _added.Select(t => t.TrackId).ToList());
        Assert.Equal(Enumerable.Range(0, 97), _added.Select(t => t.Position));
        Assert.NotNull(_header);
        Assert.Equal(97, _header.TrackCount);
        Assert.Equal(97 * 200, _header.Duration);
    }

    [Fact(DisplayName = "top_with_no_existing_track_creates_nothing")]
    public async Task Handle_NoTrackLeft_FailsWithoutCreatingAnything()
    {
        // Arrange
        SetupTop([1, 2, 3]);
        _tracks.Setup(t => t.GetByIdAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync((TrackEntity?)null);

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("recap.playlist_empty");
        _headers.Verify(h => h.AddAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
        _playlistTracks.Verify(r => r.AddAsync(It.IsAny<PlaylistTrackEntity>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "unavailable_recap_fails_with_its_error_and_creates_nothing")]
    public async Task Handle_RecapUnavailable_ForwardsTheError()
    {
        // Arrange
        _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>().Returns(Result<YearRecapDto>.Fail(new NotFoundError("recap.unreadable", "unreadable")));

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("recap.unreadable");
        _headers.Verify(h => h.AddAsync(It.IsAny<PlaylistHeaderEntity>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "failure_while_adding_tracks_rolls_back_and_fails")]
    public async Task Handle_TrackInsertThrows_RollsBack()
    {
        // Arrange
        SetupTop([1, 2]);
        SetupExistingTracks([1, 2]);
        _playlistTracks.Setup(r => r.AddAsync(It.IsAny<PlaylistTrackEntity>(), It.IsAny<RepositoryConnectionKind>())).ThrowsAsync(new InvalidOperationException("boom"));

        // Act
        Result<YearTopPlaylistResult> result = await CreateHandler().Handle(new CreateYearTopPlaylistRequest(2026, "Top 2026"), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("recap.playlist_failed");
        _transaction.Verify(t => t.Rollback(), Times.Once);
        _transaction.Verify(t => t.Commit(), Times.Never);
    }

    [Theory(DisplayName = "year_and_name_are_validated")]
    [InlineData(2026, "Top 2026", true)]
    [InlineData(2025, "Top 2025", false)]
    [InlineData(2026, "", false)]
    [InlineData(2026, "   ", false)]
    public async Task Validate_YearAndName_ChecksBoth(int year, string name, bool expected)
    {
        // Act
        ValidationResult result = await new CreateYearTopPlaylistRequestValidator().ValidateAsync(new CreateYearTopPlaylistRequest(year, name), CancellationToken.None);

        // Assert
        Assert.Equal(expected, result.IsValid);
    }
}