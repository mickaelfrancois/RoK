using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public sealed class ScrobbleQueueRepositoryTests : IDisposable
{
    private const EScrobbleService OtherService = (EScrobbleService)1;

    private readonly SqliteDatabaseFixture _fixture = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
    private readonly ScrobbleQueueRepository _repository;

    public ScrobbleQueueRepositoryTests()
    {
        _repository = new ScrobbleQueueRepository(() => new SqliteConnection(_fixture.ConnectionString), _time);
    }

    public void Dispose()
    {
        _fixture.Dispose();
    }

    private static ScrobbleEntry Entry(EScrobbleService service, long startedAtUnix, string artist = "Artist", string title = "Title") =>
        new(service, artist, title, "Album", null, 3, 200, startedAtUnix);

    [Fact(DisplayName = "add_then_get_batch_round_trips_every_column")]
    public async Task AddThenGetBatch_RoundTripsEveryColumn()
    {
        // Arrange
        var entry = new ScrobbleEntry(EScrobbleService.ListenBrainz, "Artist", "Title", "Album", "Album Artist", 7, 215, 1_700_000_000);

        // Act
        bool added = await _repository.AddAsync(entry, CancellationToken.None);
        var batch = await _repository.GetBatchAsync(EScrobbleService.ListenBrainz, 10, CancellationToken.None);

        // Assert
        Assert.True(added);
        var queued = Assert.Single(batch);
        Assert.Equal(entry, queued.Entry);
        Assert.Equal(0, queued.Attempts);
    }

    [Fact(DisplayName = "add_stamps_creation_instant_in_unix_seconds")]
    public async Task Add_StampsCreationInstantInUnixSeconds()
    {
        // Act
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000), CancellationToken.None);

        // Assert
        long createdAt = _fixture.Connection.ExecuteScalar<long>("SELECT createdAtUnix FROM scrobbleQueue");
        Assert.Equal(_time.GetUtcNow().ToUnixTimeSeconds(), createdAt);
    }

    [Fact(DisplayName = "add_same_listen_twice_keeps_one_row")]
    public async Task Add_SameListenTwice_KeepsOneRow()
    {
        // Arrange
        var entry = Entry(EScrobbleService.ListenBrainz, 1000);

        // Act
        bool first = await _repository.AddAsync(entry, CancellationToken.None);
        bool second = await _repository.AddAsync(entry, CancellationToken.None);

        // Assert
        Assert.True(first);
        Assert.False(second);
        Assert.Equal(1, await _repository.CountAsync(EScrobbleService.ListenBrainz, CancellationToken.None));
    }

    [Fact(DisplayName = "add_same_listen_for_two_services_keeps_two_rows")]
    public async Task Add_SameListenForTwoServices_KeepsTwoRows()
    {
        // Act
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000), CancellationToken.None);
        await _repository.AddAsync(Entry(OtherService, 1000), CancellationToken.None);

        // Assert
        Assert.Equal(1, await _repository.CountAsync(EScrobbleService.ListenBrainz, CancellationToken.None));
        Assert.Equal(1, await _repository.CountAsync(OtherService, CancellationToken.None));
    }

    [Fact(DisplayName = "get_batch_respects_max_order_and_service")]
    public async Task GetBatch_RespectsMaxOrderAndService()
    {
        // Arrange
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 3000, title: "C"), CancellationToken.None);
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000, title: "A"), CancellationToken.None);
        await _repository.AddAsync(Entry(OtherService, 500, title: "Other"), CancellationToken.None);
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 2000, title: "B"), CancellationToken.None);

        // Act
        var batch = await _repository.GetBatchAsync(EScrobbleService.ListenBrainz, 2, CancellationToken.None);

        // Assert
        Assert.Equal(["A", "B"], batch.Select(q => q.Entry.Title).ToArray());
    }

    [Fact(DisplayName = "delete_removes_only_the_given_rows")]
    public async Task Delete_RemovesOnlyTheGivenRows()
    {
        // Arrange
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000, title: "A"), CancellationToken.None);
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 2000, title: "B"), CancellationToken.None);
        var batch = await _repository.GetBatchAsync(EScrobbleService.ListenBrainz, 10, CancellationToken.None);

        // Act
        await _repository.DeleteAsync([batch[0].Id], CancellationToken.None);

        // Assert
        var remaining = await _repository.GetBatchAsync(EScrobbleService.ListenBrainz, 10, CancellationToken.None);
        Assert.Equal("B", Assert.Single(remaining).Entry.Title);
    }

    [Fact(DisplayName = "delete_with_no_ids_does_nothing")]
    public async Task Delete_WithNoIds_DoesNothing()
    {
        // Arrange
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000), CancellationToken.None);

        // Act
        await _repository.DeleteAsync([], CancellationToken.None);

        // Assert
        Assert.Equal(1, await _repository.CountAsync(EScrobbleService.ListenBrainz, CancellationToken.None));
    }

    [Fact(DisplayName = "increment_attempts_updates_only_the_given_rows")]
    public async Task IncrementAttempts_UpdatesOnlyTheGivenRows()
    {
        // Arrange
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000, title: "A"), CancellationToken.None);
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 2000, title: "B"), CancellationToken.None);
        var batch = await _repository.GetBatchAsync(EScrobbleService.ListenBrainz, 10, CancellationToken.None);

        // Act
        await _repository.IncrementAttemptsAsync([batch[0].Id], CancellationToken.None);

        // Assert
        var reloaded = await _repository.GetBatchAsync(EScrobbleService.ListenBrainz, 10, CancellationToken.None);
        Assert.Equal([1, 0], reloaded.Select(q => q.Attempts).ToArray());
    }

    [Fact(DisplayName = "purge_removes_only_the_given_service")]
    public async Task Purge_RemovesOnlyTheGivenService()
    {
        // Arrange
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 1000), CancellationToken.None);
        await _repository.AddAsync(Entry(EScrobbleService.ListenBrainz, 2000, title: "B"), CancellationToken.None);
        await _repository.AddAsync(Entry(OtherService, 1000), CancellationToken.None);

        // Act
        int purged = await _repository.PurgeAsync(EScrobbleService.ListenBrainz, CancellationToken.None);

        // Assert
        Assert.Equal(2, purged);
        Assert.Equal(0, await _repository.CountAsync(EScrobbleService.ListenBrainz, CancellationToken.None));
        Assert.Equal(1, await _repository.CountAsync(OtherService, CancellationToken.None));
    }
}