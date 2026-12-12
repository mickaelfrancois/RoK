using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Messages;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Scrobbling;

public class ScrobbleQueueFlusherTests
{
    private readonly ScrobbleTestSupport _support = new();
    private readonly long _now = ScrobbleTestSupport.Start.ToUnixTimeSeconds();

    private ScrobbleQueueFlusher BuildSut() =>
        new(_support.Queue.Object, _support.Clients, _support.BuildAccounts(), _support.Network.Object, _support.Messenger, _support.Time, NullLogger<ScrobbleQueueFlusher>.Instance);

    private void GivenQueued(EScrobbleService service, params QueuedScrobble[] rows) =>
        _support.Queue.Setup(q => q.GetBatchAsync(service, It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(rows);

    private QueuedScrobble Row(EScrobbleService service, long id, int attempts = 0, long? startedAt = null) =>
        new(id, ScrobbleTestSupport.Entry(service, startedAt ?? _now - 60, $"Song {id}"), attempts);

    private static void GivenSubmit(Mock<IScrobbleServiceClient> client, Func<int, ScrobbleSubmitResult> result) =>
        client.Setup(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ScrobbleEntry> entries, CancellationToken _) => result(entries.Count));

    [Fact(DisplayName = "accepted_scrobbles_are_deleted")]
    public async Task FlushAsync_AcceptedBatch_DeletesRows()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1), Row(EScrobbleService.ListenBrainz, 2));
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Accepted));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 1, 2 })), It.IsAny<CancellationToken>()), Times.Once);
        _support.Queue.Verify(q => q.IncrementAttemptsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "dropped_scrobbles_are_deleted_and_not_retried")]
    public async Task FlushAsync_DroppedItem_DeletesRow()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Dropped("invalid")));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Single() == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "queued_scrobble_survives_failed_send")]
    public async Task FlushAsync_Retry_KeepsRowThenResendsWithSameTimestamp()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        QueuedScrobble row = Row(EScrobbleService.ListenBrainz, 1);
        GivenQueued(EScrobbleService.ListenBrainz, row);
        var sent = new List<ScrobbleEntry>();
        int calls = 0;
        _support.ListenBrainz.Setup(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ScrobbleEntry> entries, CancellationToken _) =>
            {
                sent.AddRange(entries);

                return ++calls == 1
                    ? ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Retry)
                    : ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Accepted);
            });

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert the first failure keeps the row
        _support.Queue.Verify(q => q.IncrementAttemptsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.Queue.Verify(q => q.DeleteAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);

        // Act
        _support.Time.Advance(ScrobbleQueueFlusher.InitialBackoff);
        await sut.PendingFlush;

        // Assert the retry resends the same listen and removes it
        Assert.Equal(2, sent.Count);
        Assert.Equal(sent[0], sent[1]);
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Single() == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "failed_service_is_not_called_again_before_its_backoff_ends")]
    public async Task FlushAsync_DuringBackoff_SkipsTheService()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Retry));
        await sut.FlushAsync(CancellationToken.None);

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.ListenBrainz.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "row_is_dropped_after_too_many_failed_attempts")]
    public async Task FlushAsync_PartialRetryAtAttemptLimit_DropsRow()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(
            EScrobbleService.ListenBrainz,
            Row(EScrobbleService.ListenBrainz, 1, attempts: ScrobbleQueueFlusher.MaxAttempts - 1),
            Row(EScrobbleService.ListenBrainz, 2));
        GivenSubmit(_support.ListenBrainz, _ => new ScrobbleSubmitResult(false, [ScrobbleItemResult.Retry, ScrobbleItemResult.Accepted]));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.OrderBy(i => i).SequenceEqual(new long[] { 1, 2 })), It.IsAny<CancellationToken>()), Times.Once);
        _support.Queue.Verify(q => q.IncrementAttemptsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "service_outage_never_drops_queued_rows")]
    public async Task FlushAsync_WholeBatchRetryAtAttemptLimit_KeepsRows()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(
            EScrobbleService.ListenBrainz,
            Row(EScrobbleService.ListenBrainz, 1, attempts: ScrobbleQueueFlusher.MaxAttempts - 1),
            Row(EScrobbleService.ListenBrainz, 2, attempts: ScrobbleQueueFlusher.MaxAttempts - 1));
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Retry));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.DeleteAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.Queue.Verify(q => q.IncrementAttemptsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "offline_failure_does_not_use_up_attempts")]
    public async Task FlushAsync_RetryWhileOffline_DoesNotCountAnAttempt()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1, attempts: ScrobbleQueueFlusher.MaxAttempts - 1));
        _support.ListenBrainz.Setup(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ScrobbleEntry> entries, CancellationToken _) =>
            {
                _support.Network.SetupGet(n => n.IsConnected).Returns(false);

                return ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Retry);
            });

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.DeleteAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.Queue.Verify(q => q.IncrementAttemptsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "network_return_flushes_queue")]
    public async Task ConnectivityChanged_ToConnected_TriggersAFlush()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        sut.Start();
        await sut.PendingFlush;
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Accepted));

        // Act
        _support.Network.Raise(n => n.ConnectivityChanged += null, _support.Network.Object, true);
        await sut.PendingFlush;

        // Assert
        _support.ListenBrainz.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "nothing_is_sent_while_offline")]
    public async Task FlushAsync_Offline_DoesNotCallServices()
    {
        // Arrange
        _support.Network.SetupGet(n => n.IsConnected).Returns(false);
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.ListenBrainz.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "start_flushes_the_queue_left_by_a_previous_session")]
    public async Task Start_WithQueuedRows_SendsThem()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.LastFm, Row(EScrobbleService.LastFm, 1));
        GivenSubmit(_support.LastFm, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Accepted));

        // Act
        sut.Start();
        await sut.PendingFlush;

        // Assert
        _support.LastFm.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "crash_between_accept_and_delete_resends_the_same_listen_without_new_row")]
    public async Task FlushAsync_DeleteFails_NextPassResendsSameListen()
    {
        // Arrange
        _support.Queue.SetupSequence(q => q.DeleteAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .Throws(new InvalidOperationException("database is locked"))
            .Returns(Task.CompletedTask);
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));
        var sent = new List<ScrobbleEntry>();
        _support.ListenBrainz.Setup(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ScrobbleEntry> entries, CancellationToken _) =>
            {
                sent.AddRange(entries);

                return ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Accepted);
            });

        // Act
        await sut.FlushAsync(CancellationToken.None);
        _support.Time.Advance(ScrobbleQueueFlusher.InitialBackoff);
        await sut.PendingFlush;

        // Assert
        Assert.Equal(2, sent.Count);
        Assert.Equal(sent[0], sent[1]);
        _support.Queue.Verify(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "auth_invalid_stops_that_service_and_keeps_the_queue")]
    public async Task FlushAsync_AuthInvalid_FlagsReconnectAndOtherServiceContinues()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        var states = new List<ScrobbleAccountStateChanged>();
        _ = _support.Messenger.Subscribe<ScrobbleAccountStateChanged>(states.Add);
        GivenQueued(EScrobbleService.LastFm, Row(EScrobbleService.LastFm, 1));
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 2));
        _support.LastFm.Setup(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>())).ReturnsAsync(ScrobbleSubmitResult.AuthInvalid());
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Accepted));

        // Act
        await sut.FlushAsync(CancellationToken.None);
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        ScrobbleAccountStateChanged change = Assert.Single(states);
        Assert.Equal(new ScrobbleAccountStateChanged(EScrobbleService.LastFm, EScrobbleAccountState.ReconnectRequired), change);
        _support.LastFm.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Once);
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Single() == 1), It.IsAny<CancellationToken>()), Times.Never);
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Single() == 2), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact(DisplayName = "last_fm_rows_older_than_14_days_are_dropped_but_not_listenbrainz_ones")]
    public async Task FlushAsync_OldRows_DroppedForLastFmOnly()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        long old = _now - (15 * 86400);
        GivenQueued(EScrobbleService.LastFm, Row(EScrobbleService.LastFm, 1, startedAt: old));
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 2, startedAt: old));
        GivenSubmit(_support.LastFm, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Accepted));
        GivenSubmit(_support.ListenBrainz, count => ScrobbleSubmitResult.ForAll(count, ScrobbleItemResult.Accepted));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.DeleteAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Single() == 1), It.IsAny<CancellationToken>()), Times.Once);
        _support.LastFm.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Never);
        _support.ListenBrainz.Verify(c => c.SubmitAsync(It.Is<IReadOnlyList<ScrobbleEntry>>(e => e.Single().StartedAtUnix == old), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "disabled_service_queue_is_not_sent")]
    public async Task FlushAsync_DisabledService_IsSkipped()
    {
        // Arrange
        _support.Options.Object.ListenBrainzScrobblingEnabled = false;
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));

        // Act
        await sut.FlushAsync(CancellationToken.None);

        // Assert
        _support.ListenBrainz.Verify(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "simultaneous_triggers_never_run_two_sends_at_once")]
    public async Task FlushAsync_ConcurrentCalls_SendOneAtATime()
    {
        // Arrange
        using ScrobbleQueueFlusher sut = BuildSut();
        GivenQueued(EScrobbleService.ListenBrainz, Row(EScrobbleService.ListenBrainz, 1));
        var entered = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        int running = 0;
        int maxRunning = 0;
        int calls = 0;
        _support.ListenBrainz.Setup(c => c.SubmitAsync(It.IsAny<IReadOnlyList<ScrobbleEntry>>(), It.IsAny<CancellationToken>()))
            .Returns(async (IReadOnlyList<ScrobbleEntry> entries, CancellationToken _) =>
            {
                int now = Interlocked.Increment(ref running);
                InterlockedMax(ref maxRunning, now);
                Interlocked.Increment(ref calls);
                entered.TrySetResult();
                await release.Task;
                Interlocked.Decrement(ref running);

                return ScrobbleSubmitResult.ForAll(entries.Count, ScrobbleItemResult.Accepted);
            });

        // Act
        Task first = sut.FlushAsync(CancellationToken.None);
        await entered.Task;
        Task second = sut.FlushAsync(CancellationToken.None);
        await second;
        release.SetResult();
        await first;

        // Assert
        Assert.Equal(1, maxRunning);
        Assert.Equal(2, calls);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;

        do
        {
            current = Volatile.Read(ref target);

            if (value <= current)
                return;
        }
        while (Interlocked.CompareExchange(ref target, value, current) != current);
    }
}