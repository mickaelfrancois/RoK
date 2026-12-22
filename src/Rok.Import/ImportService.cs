using System.Diagnostics;
using CleanArch.DevKit.Guards;
using Microsoft.Extensions.Logging;
using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Import.Services;
using Rok.Shared;

namespace Rok.Import;

public class ImportService(
IFolderResolver folderResolver,
IAppOptions options,
ILibraryCounterRepository libraryCounterRepository,
TrackImport importTrack,
GenreImport importGenre,
AlbumImport importAlbum,
ArtistImport importArtist,
ICleanLibrary cleanLibraryService,
ITelemetryClient telemetryClient,
ImportProgressService progressService,
ImportTrackingService trackingService,
FileSystemService fileSystemService,
FolderImportProcessor folderProcessor,
PostImportDominantColorTask postImportDominantColorTask,
PostImportApiEnrichmentTask postImportApiEnrichmentTask,
ImportMessageThrottler messageThrottler,
ILibraryWriteGate libraryWriteGate,
ILogger<ImportService> logger) : IImport
{
    public bool UpdateInProgress { get; private set; }
    public ImportStatisticsDto Statistics { get; private set; } = new();

    private readonly IFolderResolver _folderResolver = Guard.NotNull(folderResolver);
    private readonly ILogger<ImportService> _logger = Guard.NotNull(logger);
    private readonly IAppOptions _options = Guard.NotNull(options);
    private readonly ICleanLibrary _cleanLibraryService = Guard.NotNull(cleanLibraryService);
    private readonly ILibraryCounterRepository _libraryCounterRepository = Guard.NotNull(libraryCounterRepository);
    private readonly TrackImport _importTrack = Guard.NotNull(importTrack);
    private readonly AlbumImport _importAlbum = Guard.NotNull(importAlbum);
    private readonly ArtistImport _importArtist = Guard.NotNull(importArtist);
    private readonly GenreImport _importGenre = Guard.NotNull(importGenre);
    private readonly ImportProgressService _progressService = Guard.NotNull(progressService);
    private readonly ImportTrackingService _trackingService = Guard.NotNull(trackingService);
    private readonly FileSystemService _fileSystemService = Guard.NotNull(fileSystemService);
    private readonly FolderImportProcessor _folderProcessor = Guard.NotNull(folderProcessor);
    private readonly ImportMessageThrottler _messageThrottler = Guard.NotNull(messageThrottler);
    private readonly ILibraryWriteGate _libraryWriteGate = Guard.NotNull(libraryWriteGate);
    private readonly PostImportDominantColorTask _postImportDominantColorTask = Guard.NotNull(postImportDominantColorTask);
    private readonly PostImportApiEnrichmentTask _postImportApiEnrichmentTask = Guard.NotNull(postImportApiEnrichmentTask);

    private CancellationTokenSource? _cts;
    private Task _runningTask = Task.CompletedTask;
    private bool _hasInaccessibleFolder;

    public void Start(int delayInSeconds)
    {
        Guard.NotNegative(delayInSeconds);

        if (_options.LibraryTokens is null)
        {
            _logger.LogWarning("No library tokens configured, import process will not start.");
            return;
        }

        if (UpdateInProgress)
            return;

        _cts = new CancellationTokenSource();
        UpdateInProgress = true;

        _messageThrottler.Reset();

        _progressService.ReportRunning();
        var stopwatch = Stopwatch.StartNew();

        _runningTask = RunImportAsync(delayInSeconds, stopwatch);
    }

    public async Task StopAsync()
    {
        if (_cts is null || !UpdateInProgress)
            return;

        await _cts.CancelAsync();

        try
        {
            await _runningTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (OperationCanceledException)
        {
            // Expected.
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("Import did not stop within the expected timeout.");
        }
    }

    private async Task RunImportAsync(int delayInSeconds, Stopwatch stopwatch)
    {
        try
        {
            if (delayInSeconds > 0)
                await Task.Delay(TimeSpan.FromSeconds(delayInSeconds), _cts!.Token);

            using IDisposable lease = await _libraryWriteGate.EnterAsync(_cts!.Token);

            await Task.Run(() => ImportAsync(_cts!.Token), _cts!.Token);
        }
        catch (OperationCanceledException)
        {
            // Expected exception when cancelling the import process, no action needed.
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "An exception occurred while refreshing library: {Message}", ex.Message);
            await telemetryClient.CaptureExceptionAsync(ex);
        }
        finally
        {
            _logger.LogTrace("Files read: {FilesRead}, Tracks imported: {TracksImported}, Albums imported: {AlbumImported}, Artists imported: {ArtistImported}, Genres imported: {GenreImported}. End of refresh library in {ElapsedMilliseconds} ms.",
                Statistics.FilesRead, Statistics.TracksImported, Statistics.AlbumsImported,
                Statistics.ArtistsImported, Statistics.GenresImported, stopwatch.ElapsedMilliseconds);

            UpdateInProgress = false;
            _progressService.ReportStopped(Statistics);

            _cts?.Dispose();
        }
    }

    public async Task ImportAsync(CancellationToken cancellationToken)
    {
        bool errorOccurred = false;

        InitializeImport();

        await LoadCachesAsync();

        (List<string> pathsToImport, bool tokenUnresolved) = await GetLibraryImportPathsAsync(cancellationToken);

        errorOccurred |= tokenUnresolved;

        foreach (string path in pathsToImport)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            using (PerfLogger perfLogger = new PerfLogger(_logger).Parameters(path))
            {
                errorOccurred |= await ImportPathAsync(path, cancellationToken);
            }
        }

        if (!errorOccurred && !cancellationToken.IsCancellationRequested && !IsLibraryReadEmptyWhileDatabaseIsNot())
            await CleanDataAsync(cancellationToken);

        await UpdateStatisticsAsync();

        if (_hasInaccessibleFolder)
            _ = telemetryClient.CaptureEventAsync("import", "inaccessible_folder");

        if (cancellationToken.IsCancellationRequested)
            return;

        if (!errorOccurred)
            await _postImportDominantColorTask.RunAsync(cancellationToken);

        if (!errorOccurred)
            await _postImportApiEnrichmentTask.RunAsync(cancellationToken);

        _ = SendMetricsAsync();
    }

    private void InitializeImport()
    {
        Statistics = new();
        _trackingService.Clear();
        _messageThrottler.Reset();
        _hasInaccessibleFolder = false;
    }

    /// <summary>
    /// Tells whether the scan read no track at all while the database holds some.
    /// The clean step is then skipped: a vanished drive, a changed token or a broken share look exactly like an emptied library,
    /// and deleting every track would lose the listening history for good.
    /// Trade-off: a library emptied on purpose (every file deleted or every folder removed) is never cleaned while the database
    /// still holds tracks; safety wins over completeness, and the warning is logged on every scan.
    /// </summary>
    private bool IsLibraryReadEmptyWhileDatabaseIsNot()
    {
        if (_importTrack.CountInCache == 0 || _trackingService.GetTrackedIds().Any())
            return false;

        _logger.LogWarning("No track was read while the database holds {Count} tracks, the clean step is skipped.", _importTrack.CountInCache);

        return true;
    }

    private async Task<(List<string> Paths, bool TokenUnresolved)> GetLibraryImportPathsAsync(CancellationToken cancellationToken)
    {
        List<string> pathsToImport = new();
        bool tokenUnresolved = false;

        foreach (string token in _options.LibraryTokens)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            List<string> folderPaths = await _folderResolver.GetPathFromTokenAsync(token).ConfigureAwait(false);

            if (folderPaths.Count == 0)
            {
                tokenUnresolved = true;
                _logger.LogError("A library token could not be resolved to a folder, the clean step will be skipped.");
            }

            pathsToImport = pathsToImport.Union(folderPaths, StringComparer.OrdinalIgnoreCase).ToList();
        }

        return (pathsToImport, tokenUnresolved);
    }

    private async Task<bool> ImportPathAsync(string path, CancellationToken cancellationToken)
    {
        bool errorOccurred = false;
        int folderRead = 0;
        int lastProgression = 0;

        if (!Directory.Exists(path))
        {
            _logger.LogWarning("The library folder '{Path}' does not exist or is unreachable (disconnected drive or share?), it is skipped and so are the clean, dominant color and API enrichment steps.", path);
            _ = telemetryClient.CaptureEventAsync("import", "missing_library_folder");

            return true;
        }

        try
        {
            await _folderProcessor.ImportFolderAsync(path, Statistics, cancellationToken);
        }
        catch (Exception ex)
        {
            errorOccurred = true;
            _logger.LogCritical(ex, "An exception occurred while importing music of '{Path}'.", path);
            _ = telemetryClient.CaptureExceptionAsync(ex);
        }

        List<string> subFolders;

        try
        {
            subFolders = _fileSystemService.GetFoldersByCreationDate(path);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "An exception occurred while listing the folders of '{Path}'.", path);
            _ = telemetryClient.CaptureExceptionAsync(ex);

            return true;
        }

        foreach (string subFolder in subFolders)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                await _folderProcessor.ImportFolderAsync(subFolder, Statistics, cancellationToken);

                folderRead++;
                int progression = folderRead * 100 / subFolders.Count;

                if (lastProgression != progression)
                {
                    _progressService.ReportProgress(progression);
                    lastProgression = progression;
                }
            }
            catch (UnauthorizedAccessException)
            {
                _hasInaccessibleFolder = true;
                int keptTracks = _folderProcessor.KeepTracksOfInaccessibleFolder(subFolder);
                _logger.LogWarning("The folder '{Path}' is not accessible, it is skipped and its {Count} known tracks are kept.", subFolder, keptTracks);
            }
            catch (Exception ex)
            {
                errorOccurred = true;
                _logger.LogCritical(ex, "An exception occurred while importing music of '{Path}'.", subFolder);
                _ = telemetryClient.CaptureExceptionAsync(ex);
            }
        }

        return errorOccurred;
    }

    private async Task UpdateStatisticsAsync()
    {
        // An import that changed nothing must not pay for the recount.
        if (!_trackingService.HasLibraryChanges())
            return;

        // Runs without the import token: the pass is a short set of counter writes, and skipping it after a
        // cancellation would leave the albums created by the aborted run with a zero track count for good.
        CancellationToken cancellationToken = CancellationToken.None;

        _progressService.ReportUpdateData();

        using (PerfLogger perfLogger = new PerfLogger(_logger).Parameters("Update statistics"))
        {
            int corrected = await _libraryCounterRepository.RecountAllAsync(cancellationToken);

            _logger.LogInformation("{Corrected} album, artist or genre counters corrected.", corrected);
        }
    }

    private Task SendMetricsAsync()
    {
        return telemetryClient.CaptureEventAsync("metrics", "library", new Dictionary<string, object>
        {
            ["tracks"] = _importTrack.CountInCache,
            ["artists"] = _importArtist.CountInCache,
            ["genres"] = _importGenre.CountInCache,
            ["albums"] = _importAlbum.CountInCache
        });
    }

    private async Task CleanDataAsync(CancellationToken cancellationToken)
    {
        using (PerfLogger perfLogger = new PerfLogger(_logger).Parameters("Clean data"))
        {
            _progressService.ReportCleanData();

            CleanLibraryResult? result = await _cleanLibraryService.CleanAsync(_trackingService.GetTrackedIds().ToList(), Statistics, cancellationToken);

            if (result is null)
                return;

            foreach (long albumId in result.AlbumIds)
                _trackingService.AlbumUpdated(albumId);

            foreach (long artistId in result.ArtistIds)
                _trackingService.ArtistUpdated(artistId);

            foreach (long genreId in result.GenreIds)
                _trackingService.GenreUpdated(genreId);
        }
    }

    private async Task LoadCachesAsync()
    {
        using (PerfLogger perfLogger = new PerfLogger(_logger).Parameters("LoadCaches"))
        {
            await _importTrack.LoadCacheAsync();
            await _importAlbum.LoadCacheAsync();
            await _importArtist.LoadCacheAsync();
            await _importGenre.LoadCacheAsync();
        }
    }
}