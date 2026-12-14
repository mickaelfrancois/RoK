using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Interfaces;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class AppShutdownTests
{
    private readonly Mock<ISettingsFile> _settingsFile = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly Mock<IImport> _import = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();
    private readonly FakeTimeProvider _timeProvider = new();
    private readonly List<string> _calls = [];

    public AppShutdownTests()
    {
        _settingsFile.Setup(s => s.SaveAsync(It.IsAny<IAppOptions>())).Callback(() => _calls.Add("save")).Returns(Task.CompletedTask);
        _import.Setup(i => i.StopAsync()).Callback(() => _calls.Add("stop import")).Returns(Task.CompletedTask);
        _telemetry.Setup(t => t.CaptureEventAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>?>())).Returns(Task.CompletedTask);
    }

    private AppShutdown CreateSut()
        => new(_settingsFile.Object, _appOptions.Object, _import.Object, _telemetry.Object, _timeProvider, NullLogger<AppShutdown>.Instance);

    [Fact(DisplayName = "shutdown_saves_settings_before_stopping_the_import")]
    public async Task RunAsync_SavesSettingsBeforeStoppingImport()
    {
        // Arrange
        AppShutdown sut = CreateSut();

        // Act
        bool ran = await sut.RunAsync(3, []);

        // Assert
        Assert.True(ran);
        Assert.Equal(["save", "stop import"], _calls);
        _settingsFile.Verify(s => s.SaveAsync(_appOptions.Object), Times.Once);
    }

    [Fact(DisplayName = "shutdown_saves_settings_when_the_import_stop_throws")]
    public async Task RunAsync_ImportStopThrows_StillSavesAndSendsStopEvent()
    {
        // Arrange
        _import.Setup(i => i.StopAsync()).ThrowsAsync(new InvalidOperationException("boom"));
        AppShutdown sut = CreateSut();

        // Act
        bool ran = await sut.RunAsync(0, []);

        // Assert
        Assert.True(ran);
        _settingsFile.Verify(s => s.SaveAsync(_appOptions.Object), Times.Once);
        _telemetry.Verify(t => t.CaptureEventAsync("Event", "Stop", It.IsAny<Dictionary<string, object>?>()), Times.Once);
    }

    [Fact(DisplayName = "shutdown_stops_the_import_when_saving_the_settings_throws")]
    public async Task RunAsync_SaveThrows_StillStopsImport()
    {
        // Arrange
        _settingsFile.Setup(s => s.SaveAsync(It.IsAny<IAppOptions>())).ThrowsAsync(new IOException("locked"));
        AppShutdown sut = CreateSut();

        // Act
        bool ran = await sut.RunAsync(0, []);

        // Assert
        Assert.True(ran);
        _import.Verify(i => i.StopAsync(), Times.Once);
    }

    [Fact(DisplayName = "shutdown_runs_every_release_action_even_when_one_throws")]
    public async Task RunAsync_ReleaseActionThrows_RunsTheOthersAndStopsImport()
    {
        // Arrange
        AppShutdown sut = CreateSut();
        List<Action> releaseActions =
        [
            () => _calls.Add("release 1"),
            () => throw new ObjectDisposedException("thumb bar"),
            () => _calls.Add("release 3")
        ];

        // Act
        await sut.RunAsync(0, releaseActions);

        // Assert
        Assert.Equal(["save", "release 1", "release 3", "stop import"], _calls);
    }

    [Fact(DisplayName = "shutdown_gives_up_on_a_hanging_stop_event_after_the_timeout")]
    public async Task RunAsync_TelemetryHangs_CompletesAfterTheTimeout()
    {
        // Arrange
        TaskCompletionSource neverCompletes = new();
        _telemetry.Setup(t => t.CaptureEventAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>?>())).Returns(neverCompletes.Task);
        AppShutdown sut = CreateSut();

        // Act
        Task<bool> run = sut.RunAsync(0, []);
        bool completedBeforeTimeout = run.IsCompleted;
        _timeProvider.Advance(AppShutdown.TelemetryTimeout);
        bool ran = await run.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.False(completedBeforeTimeout);
        Assert.True(ran);
    }

    [Fact(DisplayName = "shutdown_runs_only_once")]
    public async Task RunAsync_CalledTwice_SecondCallDoesNothing()
    {
        // Arrange
        AppShutdown sut = CreateSut();
        await sut.RunAsync(0, []);

        // Act
        bool ranAgain = await sut.RunAsync(0, []);

        // Assert
        Assert.False(ranAgain);
        Assert.True(sut.HasStarted);
        _settingsFile.Verify(s => s.SaveAsync(It.IsAny<IAppOptions>()), Times.Once);
        _import.Verify(i => i.StopAsync(), Times.Once);
    }

    [Fact(DisplayName = "shutdown_sends_the_listened_tracks_count_with_the_stop_event")]
    public async Task RunAsync_SendsTracksListened()
    {
        // Arrange
        AppShutdown sut = CreateSut();

        // Act
        await sut.RunAsync(12, []);

        // Assert
        _telemetry.Verify(t => t.CaptureEventAsync("Event", "Stop", It.Is<Dictionary<string, object>?>(p => p != null && (int)p["tracksListened"] == 12)), Times.Once);
    }
}