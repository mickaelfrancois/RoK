using System.Runtime.CompilerServices;
using Rok.Application.Messages;
using Rok.ViewModels.Track.Services;

namespace Rok.PresentationTests.ViewModels.Track.Services;

public sealed class TrackScoreRegistryTests
{
    private readonly CountingMessenger _messenger = new();

    [Fact(DisplayName = "registry_subscribes_once_whatever_the_number_of_registered_rows")]
    public void Register_ManyRows_KeepsASingleSubscription()
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        var targets = new List<RecordingTarget>();

        // Act
        for (long id = 1; id <= 1000; id++)
        {
            var target = new RecordingTarget();
            targets.Add(target);
            registry.Register(id, target);
        }

        // Assert
        Assert.Equal(1, _messenger.ActiveSubscriptions);
        GC.KeepAlive(targets);
    }

    [Fact(DisplayName = "registry_relays_the_score_to_every_row_of_the_track")]
    public void Send_RowsOfSameTrack_AllReceiveTheScore()
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        var first = new RecordingTarget();
        var second = new RecordingTarget();
        var other = new RecordingTarget();
        registry.Register(7, first);
        registry.Register(7, second);
        registry.Register(8, other);

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Equal([4], first.Scores);
        Assert.Equal([4], second.Scores);
        Assert.Empty(other.Scores);
    }

    [Theory(DisplayName = "registry_ignores_track_id_zero_or_negative")]
    [InlineData(0)]
    [InlineData(-3)]
    public void Register_NonPositiveId_IsIgnored(long trackId)
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        var target = new RecordingTarget();

        // Act
        registry.Register(trackId, target);

        // Assert
        Assert.Equal(0, registry.EntryCount);
    }

    [Fact(DisplayName = "unregistered_row_no_longer_receives_the_score")]
    public void Unregister_Row_StopsReceivingTheScore()
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        var target = new RecordingTarget();
        registry.Register(7, target);

        // Act
        registry.Unregister(7, target);
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Empty(target.Scores);
        Assert.Equal(0, registry.EntryCount);
    }

    [Fact(DisplayName = "registry_does_not_keep_a_row_alive")]
    public void Register_Row_DoesNotKeepItAlive()
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        WeakReference reference = RegisterAndForget(registry, 7);

        // Act
        CollectGarbage();

        // Assert
        Assert.False(reference.IsAlive);
    }

    [Fact(DisplayName = "dead_entries_of_a_track_are_purged_at_its_next_message")]
    public void Send_AfterRowsCollected_PurgesDeadEntries()
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        RegisterAndForget(registry, 7);
        RegisterAndForget(registry, 7);
        CollectGarbage();
        Assert.Equal(2, registry.EntryCount);

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Equal(0, registry.EntryCount);
    }

    [Fact(DisplayName = "index_size_stays_bounded_after_many_create_and_forget")]
    public void Register_ManyForgottenRows_KeepsTheIndexBounded()
    {
        // Arrange
        using var registry = new TrackScoreRegistry(_messenger);
        long id = 1;

        // Act
        for (int batch = 0; batch < 4; batch++)
        {
            for (int i = 0; i < 5000; i++)
                RegisterAndForget(registry, id++);

            CollectGarbage();
        }

        // Assert
        Assert.True(registry.EntryCount < 10000, $"EntryCount was {registry.EntryCount}");
    }

    [Fact(DisplayName = "disposing_the_registry_releases_its_subscription")]
    public void Dispose_Registry_ReleasesItsSubscription()
    {
        // Arrange
        var registry = new TrackScoreRegistry(_messenger);
        Assert.Equal(1, _messenger.ActiveSubscriptions);

        // Act
        using (registry)
        {
        }

        // Assert
        Assert.Equal(0, _messenger.ActiveSubscriptions);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RegisterAndForget(TrackScoreRegistry registry, long trackId)
    {
        var target = new RecordingTarget();
        registry.Register(trackId, target);

        return new WeakReference(target);
    }

    private static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private sealed class RecordingTarget : ITrackScoreTarget
    {
        public List<int> Scores { get; } = [];

        public void ApplyScore(int score) => Scores.Add(score);
    }
}