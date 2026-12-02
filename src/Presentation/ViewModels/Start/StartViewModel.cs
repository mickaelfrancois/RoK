using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Interfaces.Pictures;
using Rok.Commons;
using Rok.Import.Services;
using Rok.Pages;
using Rok.Services.Diagnostics;
using Windows.Storage;
using Windows.Storage.AccessCache;

namespace Rok.ViewModels.Start;

public sealed partial class StartViewModel : ObservableObject, IDisposable
{
    private const int KDisplayIntervalMs = 300;
    private const int KDisplayBatchSize = 4;

    // Must stay <= ImportMessageThrottler.MaxMessagesBeforeThrottle.
    // If unlock > throttle, AlbumImportedMessage stops arriving before the threshold is reached
    // and navigation falls back to the LibraryRefreshMessage Stop handler without notification.
    private const int KMinAlbumsToUnlockApp = 100;

    private readonly IAlbumPicture _albumPicture;
    private readonly NavigationService _navigationService;
    private readonly IMediator _mediator;
    private readonly IMessenger _messenger;
    private readonly IImport _importService;
    private readonly IAppOptions _appOptions;
    private readonly ISettingsFile _settingsFile;
    private readonly ITelemetryClient _telemetryClient;
    private readonly IFolderResolver _folderResolver;
    private readonly ICrashBreadcrumbs _breadcrumbs;
    private readonly List<IDisposable> _subscriptions = new();
    private readonly ILogger<StartViewModel> _logger;
    private bool _disposed;

    private readonly DispatcherQueue _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    private readonly Queue<AlbumImportedModel> _pendingAlbums = new();
    private readonly DispatcherQueueTimer _displayTimer;
    private readonly AlbumStreamPacer _displayPacer = new(KDisplayBatchSize, KMinAlbumsToUnlockApp);
    private bool _albumStreamStarted;
    private readonly string _albumsImportedMessage;
    private readonly string _importBackgroundTitle;
    private readonly string _importBackgroundMessage;
    private readonly string _errorAccessDenied;
    private readonly string _errorNoAudioFiles;
    private readonly string _errorFolderPicker;
    private readonly string _errorUnsupportedFormat;
    private readonly string _errorUnsupportedFormatSingle;
    private string _lastErrorReason = "Unknown";

    public RangeObservableCollection<AlbumImportedModel> AlbumsImported { get; } = new();

    [ObservableProperty]
    public partial bool LibraryRefreshRunning { get; set; } = true;

    [ObservableProperty]
    public partial bool ErrorOccurred { get; set; } = false;

    [ObservableProperty]
    public partial string ImportProgressText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double ImportProgress { get; set; } = 0;

    [ObservableProperty]
    public partial string? ErrorBannerMessage { get; set; }

    public StartViewModel(IAlbumPicture albumPicture, ISettingsFile settingsFile, NavigationService navigationService, IResourceService resourceService, IMediator mediator, IMessenger messenger, IImport importService, IAppOptions appOptions, ITelemetryClient telemetryClient, IFolderResolver folderResolver, ICrashBreadcrumbs breadcrumbs, ILogger<StartViewModel> logger)
    {
        _logger = logger;

        Debug.Assert(
            ImportMessageThrottler.MaxMessagesBeforeThrottle >= KMinAlbumsToUnlockApp,
            $"Throttle ({ImportMessageThrottler.MaxMessagesBeforeThrottle}) must be >= unlock threshold ({KMinAlbumsToUnlockApp}).");

        _albumPicture = albumPicture;
        _settingsFile = settingsFile;
        _navigationService = navigationService;
        _mediator = mediator;
        _messenger = messenger;
        _importService = importService;
        _appOptions = appOptions;
        _telemetryClient = telemetryClient;
        _folderResolver = folderResolver;
        _breadcrumbs = breadcrumbs;

        _albumsImportedMessage = resourceService.GetString("AlbumsImported");
        _importBackgroundTitle = resourceService.GetString("notification_import_background_title");
        _importBackgroundMessage = resourceService.GetString("notification_import_background_message");
        _errorAccessDenied = resourceService.GetString("startViewErrorAccessDenied");
        _errorNoAudioFiles = resourceService.GetString("startViewErrorNoAudio");
        _errorFolderPicker = resourceService.GetString("startViewErrorFolderPicker");
        _errorUnsupportedFormat = resourceService.GetString("startViewErrorUnsupportedFormat");
        _errorUnsupportedFormatSingle = resourceService.GetString("startViewErrorUnsupportedFormatSingle");

        _displayTimer = _dispatcherQueue.CreateTimer();
        _displayTimer.Interval = TimeSpan.FromMilliseconds(KDisplayIntervalMs);
        _displayTimer.Tick += OnDisplayTimerTick;

        _subscriptions.Add(_messenger.Subscribe<LibraryRefreshMessage>(OnLibraryRefreshMessage));
        _subscriptions.Add(_messenger.Subscribe<AlbumImportedMessage>(AlbumImported));
    }

    private async void OnLibraryRefreshMessage(LibraryRefreshMessage message)
    {
        try
        {
            await LibraryRefreshChangeAsync(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to handle the library refresh message {ProcessState}.", message.ProcessState);
            _dispatcherQueue.TryEnqueue(() => LibraryRefreshRunning = false);
        }
    }

    /// <summary>
    /// Starts revealing the imported albums. Idempotent and safe to call more than
    /// once — the caller does not need to track whether the fade-in already fired.
    /// </summary>
    public void StartAlbumStream()
    {
        if (_albumStreamStarted || _disposed)
            return;

        _albumStreamStarted = true;
        _displayTimer.Start();
    }

    private void UnregisterEvents()
    {
        _displayTimer.Stop();
        foreach (IDisposable subscription in _subscriptions)
            subscription.Dispose();
        _subscriptions.Clear();
    }

    private void OnDisplayTimerTick(DispatcherQueueTimer sender, object args)
    {
        switch (_displayPacer.Next(AlbumsImported.Count, _pendingAlbums.Count))
        {
            case AlbumStreamStep.Reveal:
                RevealNextBatch();
                break;

            case AlbumStreamStep.Leave:
                LeaveToAlbums(AlbumsImported.Count >= KMinAlbumsToUnlockApp ? "threshold" : "scan");
                break;
        }
    }

    private void RevealNextBatch()
    {
        IReadOnlyList<AlbumImportedModel> batch = _displayPacer.DrainBatch(_pendingAlbums);

        foreach (AlbumImportedModel album in batch)
            AlbumsImported.Insert(0, album);

        ImportProgressText = $"{AlbumsImported.Count} {_albumsImportedMessage}";
        ImportProgress = AlbumStreamPacer.ProgressPercent(AlbumsImported.Count, KMinAlbumsToUnlockApp);
        _breadcrumbs.Add("welcome.reveal", $"n={AlbumsImported.Count}");
    }

    /// <summary>
    /// Leaves the onboarding for the albums page. The caller must own the exit, either through
    /// <see cref="AlbumStreamStep.Leave"/> or <see cref="AlbumStreamPacer.TryLeaveNow"/>.
    /// </summary>
    private void LeaveToAlbums(string reason)
    {
        _breadcrumbs.Add("welcome.leave", $"reason={reason}");

        if (reason == "threshold")
        {
            _messenger.Send(new ShowNotificationMessage
            {
                Title = _importBackgroundTitle,
                Message = _importBackgroundMessage,
                Type = NotificationType.Informational
            });
        }

        UnregisterEvents();
        _navigationService.NavigateToAlbums();
        _navigationService.RemoveLastEntry();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        UnregisterEvents();
        _disposed = true;
    }

    private async Task LibraryRefreshChangeAsync(LibraryRefreshMessage message)
    {
        if (message.ProcessState == LibraryRefreshMessage.EState.Running)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                LibraryRefreshRunning = true;
            });
        }

        if (message.ProcessState == LibraryRefreshMessage.EState.Stop)
        {
            int trackCount = await _mediator.Send(new GetTracksCountRequest());

            IReadOnlyDictionary<string, int> unsupportedCounts = trackCount == 0 && _appOptions.LibraryTokens.Count > 0
                ? await ScanLibraryFoldersAsync()
                : new Dictionary<string, int>();

            _dispatcherQueue.TryEnqueue(() =>
            {
                LibraryRefreshRunning = false;

                if (trackCount == 0)
                {
                    ErrorOccurred = true;
                    if (_appOptions.LibraryTokens.Count > 0)
                    {
                        _lastErrorReason = "NoAudioFiles";
                        ErrorBannerMessage = BuildNoAudioBanner(unsupportedCounts);
                        _ = _telemetryClient.CaptureEventAsync("Onboarding", "NoAudioFiles", OnboardingTelemetry.BuildUnsupportedFormatProperties(unsupportedCounts));
                    }
                }
                else if (_albumStreamStarted)
                {
                    _displayPacer.RequestLeave();
                }
                else if (_displayPacer.TryLeaveNow())
                {
                    LeaveToAlbums("scan");
                }
            });
        }
    }

    private async Task<IReadOnlyDictionary<string, int>> ScanLibraryFoldersAsync()
    {
        try
        {
            List<IReadOnlyDictionary<string, int>> folderCounts = [];

            foreach (string token in _appOptions.LibraryTokens.ToList())
            {
                foreach (string path in await _folderResolver.GetPathFromTokenAsync(token))
                {
                    FolderScanResult scan = await FolderValidator.ScanAsync(path);

                    if (scan.Status != FolderValidationResult.AccessDenied)
                        folderCounts.Add(scan.UnsupportedCounts);
                }
            }

            return UnsupportedAudioSummary.Merge(folderCounts);
        }
        catch (Exception)
        {
            return new Dictionary<string, int>();
        }
    }

    private string BuildNoAudioBanner(IReadOnlyDictionary<string, int> unsupportedCounts) =>
        UnsupportedAudioSummary.BuildBannerMessage(_errorUnsupportedFormat, _errorUnsupportedFormatSingle, _errorNoAudioFiles, unsupportedCounts);

    private void AlbumImported(AlbumImportedMessage message)
    {
        _dispatcherQueue.TryEnqueue(() =>
        {
            BitmapImage? cover = null;

            if (_albumPicture.PictureFileExists(message.AlbumPath))
            {
                string filePath = _albumPicture.GetPictureFile(message.AlbumPath);
                cover = new BitmapImage(new Uri(filePath, UriKind.Absolute));
            }

            _pendingAlbums.Enqueue(new AlbumImportedModel
            {
                Name = message.Name,
                ArtistName = message.ArtistName,
                AlbumPath = message.AlbumPath,
                Picture = cover
            });
        });
    }

    public void StartInitialScan()
    {
        if (_appOptions.LibraryTokens.Count == 0)
        {
            LibraryRefreshRunning = false;
            ErrorOccurred = true;
            _lastErrorReason = "NoFolderConfigured";
            _ = _telemetryClient.CaptureEventAsync("Onboarding", "NoFolderConfigured");
            return;
        }

        _importService.Start(0);
    }

    /// <summary>
    /// Shows the folder picker error banner and reports the failure to telemetry.
    /// Must be called on the UI thread.
    /// </summary>
    /// <param name="hResult">HRESULT of the exception raised by the folder picker.</param>
    public void ReportFolderPickerFailure(int hResult)
    {
        ErrorBannerMessage = _errorFolderPicker;
        _ = _telemetryClient.CaptureEventAsync("Onboarding", "FolderPickerFailed", new Dictionary<string, object> { ["hResult"] = $"0x{hResult:X8}" });
    }

    [RelayCommand]
    private async Task AddLibraryFolderAsync(StorageFolder folder)
    {
        FolderScanResult scan = await FolderValidator.ScanAsync(folder.Path);

        if (scan.Status == FolderValidationResult.AccessDenied)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                _lastErrorReason = "FolderAccessDenied";
                ErrorBannerMessage = _errorAccessDenied;
            });
            _ = _telemetryClient.CaptureEventAsync("Onboarding", "FolderAccessDenied");
            return;
        }

        if (scan.Status == FolderValidationResult.NoAudioFiles)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                _lastErrorReason = "FolderNoAudioFiles";
                ErrorBannerMessage = BuildNoAudioBanner(scan.UnsupportedCounts);
            });
            _ = _telemetryClient.CaptureEventAsync("Onboarding", "FolderNoAudioFiles", OnboardingTelemetry.BuildUnsupportedFormatProperties(scan.UnsupportedCounts));
            return;
        }

        string token = Guid.NewGuid().ToString();
        StorageApplicationPermissions.FutureAccessList.AddOrReplace(token, folder);

        _appOptions.LibraryTokens.Clear();
        _appOptions.LibraryTokens.Add(token);
        await _settingsFile.SaveAsync(_appOptions);

        _dispatcherQueue.TryEnqueue(() =>
        {
            ErrorBannerMessage = null;
            ErrorOccurred = false;
            LibraryRefreshRunning = true;
        });

        _importService.Start(0);
    }

    /// <summary>
    /// Leaves onboarding for the radio page so the user can listen right away.
    /// Must be called on the UI thread.
    /// </summary>
    [RelayCommand]
    private void ListenToRadio()
    {
        if (!_displayPacer.TryLeaveNow())
            return;

        _breadcrumbs.Add("welcome.leave", "reason=radio");
        UnregisterEvents();
        _ = _telemetryClient.CaptureEventAsync("Onboarding", "RadioFallback", OnboardingTelemetry.BuildRadioFallbackProperties(_lastErrorReason));
        _navigationService.NavigateTo(typeof(RadiosPage));
        _navigationService.RemoveLastEntry();
    }
}