using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Scrobbling;

/// <summary>Shared mocks and builders for the scrobbling coordinator, flusher and account service tests.</summary>
internal sealed class ScrobbleTestSupport
{
    public static readonly DateTimeOffset Start = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    public ScrobbleTestSupport()
    {
        Options.SetupAllProperties();
        Options.Object.LastFmScrobblingEnabled = true;
        Options.Object.ListenBrainzScrobblingEnabled = true;

        Credentials.Setup(c => c.Get(It.IsAny<EScrobbleService>())).Returns("secret");
        Credentials.Setup(c => c.Remove(It.IsAny<EScrobbleService>())).Returns(true);
        Network.SetupGet(n => n.IsConnected).Returns(true);

        LastFm.SetupGet(c => c.Service).Returns(EScrobbleService.LastFm);
        LastFm.SetupGet(c => c.MaxBatchSize).Returns(50);
        ListenBrainz.SetupGet(c => c.Service).Returns(EScrobbleService.ListenBrainz);
        ListenBrainz.SetupGet(c => c.MaxBatchSize).Returns(50);

        Queue.Setup(q => q.AddAsync(It.IsAny<ScrobbleEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Queue.Setup(q => q.GetBatchAsync(It.IsAny<EScrobbleService>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Queue.Setup(q => q.DeleteAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        Queue.Setup(q => q.IncrementAttemptsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        Queue.Setup(q => q.PurgeAsync(It.IsAny<EScrobbleService>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);

        ListenBrainz.Setup(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        LastFm.Setup(c => c.UpdateNowPlayingAsync(It.IsAny<ScrobbleTrack>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        Time = new FakeTimeProvider(Start);
    }

    public Mock<IAppOptions> Options { get; } = new();

    public Mock<IScrobbleCredentialStore> Credentials { get; } = new();

    public Mock<INetworkStatusProvider> Network { get; } = new();

    public Mock<IScrobbleQueueRepository> Queue { get; } = new();

    public Mock<IScrobbleServiceClient> LastFm { get; } = new();

    public Mock<IScrobbleServiceClient> ListenBrainz { get; } = new();

    public Mock<ILastFmAuthClient> LastFmAuth { get; } = new();

    public Mock<IListenBrainzAuthClient> ListenBrainzAuth { get; } = new();

    public Messenger Messenger { get; } = new();

    public FakeTimeProvider Time { get; }

    public IEnumerable<IScrobbleServiceClient> Clients => [LastFm.Object, ListenBrainz.Object];

    public ScrobbleAccountService BuildAccounts() =>
        new(Credentials.Object, Options.Object, LastFmAuth.Object, ListenBrainzAuth.Object, Queue.Object, Messenger, NullLogger<ScrobbleAccountService>.Instance);

    public static ScrobbleEntry Entry(EScrobbleService service, long startedAtUnix, string title = "Song") =>
        new(service, "Artist", title, "Album", null, 1, 200, startedAtUnix);
}