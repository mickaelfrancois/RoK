namespace Rok.ViewModels.Albums.Handlers;

/// <summary>
/// Turns the library refresh messages into a single <see cref="LibraryChanged"/> event. It owns its messenger
/// subscription (one for the whole app), so any number of monitors can listen to the event without
/// multiplying the notifications.
/// </summary>
public sealed class LibraryRefreshMessageHandler : IDisposable
{
    private readonly ILogger<LibraryRefreshMessageHandler> logger;
    private readonly IDisposable _subscription;

    public LibraryRefreshMessageHandler(IMessenger messenger, ILogger<LibraryRefreshMessageHandler> logger)
    {
        this.logger = logger;
        _subscription = messenger.Subscribe<LibraryRefreshMessage>(Handle);
    }

    public bool LibraryUpdated { get; private set; }

    public event EventHandler? LibraryChanged;

    public void Handle(LibraryRefreshMessage message)
    {
        if (message.Statistics.HasAnyImport)
        {
            logger.LogInformation("Library updated with {Count} new items.", message.Statistics.TotalCount);
            LibraryUpdated = true;
            LibraryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ResetLibraryUpdatedFlag()
    {
        LibraryUpdated = false;
    }

    public void Dispose() => _subscription.Dispose();
}