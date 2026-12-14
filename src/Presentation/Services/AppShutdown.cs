namespace Rok.Services;

/// <summary>
/// Runs the application shutdown steps once, in a fixed order. Each step is isolated so that a failing
/// or hanging step never prevents the settings from being saved nor the window from closing.
/// </summary>
public sealed class AppShutdown(
    ISettingsFile settingsFile,
    IAppOptions appOptions,
    IImport importService,
    ITelemetryClient telemetryClient,
    TimeProvider timeProvider,
    ILogger<AppShutdown> logger)
{
    /// <summary>Longest wait for the stop telemetry event before giving up on it.</summary>
    public static readonly TimeSpan TelemetryTimeout = TimeSpan.FromSeconds(2);

    private int _started;

    /// <summary>True once <see cref="RunAsync"/> has been called.</summary>
    public bool HasStarted => Volatile.Read(ref _started) == 1;

    /// <summary>
    /// Saves the settings, releases the given resources, stops the import and sends the stop event.
    /// Only the first call runs the steps; later calls return false at once.
    /// </summary>
    /// <param name="tracksListened">Number of tracks listened during the session, sent with the stop event.</param>
    /// <param name="releaseActions">Resources to release, each one run even if a previous one throws.</param>
    public async Task<bool> RunAsync(int tracksListened, IReadOnlyList<Action> releaseActions)
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
            return false;

        await RunStepAsync("save settings", () => settingsFile.SaveAsync(appOptions));

        foreach (Action releaseAction in releaseActions)
        {
            await RunStepAsync("release resource", () =>
            {
                releaseAction();
                return Task.CompletedTask;
            });
        }

        await RunStepAsync("stop import", importService.StopAsync);

        await RunStepAsync("send stop event", () => telemetryClient
            .CaptureEventAsync("Event", "Stop", new Dictionary<string, object> { ["tracksListened"] = tracksListened })
            .WaitAsync(TelemetryTimeout, timeProvider));

        return true;
    }

    private async Task RunStepAsync(string stepName, Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Shutdown step '{Step}' failed: {Message}", stepName, ex.Message);
        }
    }
}