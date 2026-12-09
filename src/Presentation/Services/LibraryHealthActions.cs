using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Controls;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.LibraryHealth.Deletion;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Features.LibraryHealth.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Player;
using Rok.ViewModels.Album.Services;
using Rok.ViewModels.Artist.Services;
using Rok.ViewModels.LibraryHealth;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Rok.Services;

/// <summary>Runs the actions of the library health screen by reusing the existing services.</summary>
public class LibraryHealthActions(
    IMediator mediator,
    IPlayerService playerService,
    NavigationService navigationService,
    AlbumPictureService albumPictureService,
    ArtistPictureService artistPictureService,
    ArtistEditService artistEditService,
    ArtistMergeNotifier mergeNotifier,
    IMusicDataApiService musicDataApiService,
    IHttpClientFactory httpClientFactory,
    IAppOptions appOptions,
    ISettingsFile settingsFile,
    IMessenger messenger,
    IDialogService dialogService,
    ILogger<LibraryHealthActions> logger) : ILibraryHealthActions
{
    private const long KMaxDroppedPictureBytes = 20 * 1024 * 1024;

    private const int KMaxPictureSide = 1000;

    private const float KJpegQuality = 0.9f;

    private const string UnknownErrorCode = "unknown";

    public bool CanMerge => artistEditService.CanMerge;

    public async Task<bool> PlayTrackAsync(long trackId)
    {
        try
        {
            Result<TrackDto> result = await mediator.Send(new GetTrackByIdRequest(trackId));

            if (result.IsFailure)
                return false;

            playerService.LoadPlaylist([result.Value]);
            playerService.Play();

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to play track {TrackId} from the library health screen", trackId);

            return false;
        }
    }

    public void OpenTrack(long trackId) => navigationService.NavigateToTrack(trackId);

    public void OpenAlbum(long albumId) => navigationService.NavigateToAlbum(albumId);

    public void OpenArtist(long artistId) => navigationService.NavigateToArtist(artistId);

    public void OpenPlaylist(long playlistId) => navigationService.NavigateToPlaylist(playlistId);

    public async Task<bool> OpenAlbumFolderAsync(string albumPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(albumPath) || !Directory.Exists(albumPath))
            {
                logger.LogWarning("Album folder not found: {AlbumPath}", albumPath);

                return false;
            }

            return await Windows.System.Launcher.LaunchFolderPathAsync(albumPath);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to open album folder {AlbumPath}", albumPath);

            return false;
        }
    }

    public Task<bool> RevealFileAsync(string filePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                logger.LogWarning("Track file not found: {FilePath}", filePath);

                return Task.FromResult(false);
            }

            ProcessStartInfo startInfo = new()
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = false
            };

            Process? process = Process.Start(startInfo);
            bool started = process is not null;

            process?.Dispose();

            return Task.FromResult(started);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to reveal file {FilePath}", filePath);

            return Task.FromResult(false);
        }
    }

    public async Task<EPictureSaveResult> AddAlbumPictureAsync(long albumId, string albumPath)
    {
        if (!AlbumFolderExists(albumPath))
            return EPictureSaveResult.FolderMissing;

        BitmapImage? picture = await albumPictureService.SelectAndSavePictureAsync(albumPath);

        if (picture is null)
            return EPictureSaveResult.Cancelled;

        messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Picture));

        return EPictureSaveResult.Saved;
    }

    public async Task<EPictureSaveResult> AddArtistPictureAsync(long artistId, string artistName)
    {
        BitmapImage? picture = await artistPictureService.SelectAndSavePictureAsync(artistName);

        if (picture is null)
            return EPictureSaveResult.Cancelled;

        messenger.Send(new ArtistUpdateMessage(artistId, ActionType.Picture));

        return EPictureSaveResult.Saved;
    }

    public async Task<EPictureSaveResult> SearchAlbumPictureAsync(long albumId, string albumPath, string albumName, string? artistName)
    {
        if (!AlbumFolderExists(albumPath))
            return EPictureSaveResult.FolderMissing;

        try
        {
            if (!string.IsNullOrWhiteSpace(artistName) && !albumPictureService.PictureExists(albumPath))
            {
                (MusicDataAlbumDto? album, _) = await musicDataApiService.GetAlbumAsync(albumName, artistName, null, null);

                if (album is not null)
                {
                    await musicDataApiService.DownloadCoverAsync(album, albumPictureService.GetPictureFilePath(albumPath), CancellationToken.None);

                    if (albumPictureService.PictureExists(albumPath))
                    {
                        messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Picture));

                        return EPictureSaveResult.Saved;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download the cover of album {AlbumId} from the library health screen", albumId);
        }

        await OpenBrowserAsync(PictureSearchUrl.ForAlbum(albumName, artistName));

        return EPictureSaveResult.BrowserOpened;
    }

    public async Task<EPictureSaveResult> SearchArtistPictureAsync(long artistId, string artistName)
    {
        try
        {
            if (!artistPictureService.PictureExists(artistName))
            {
                (MusicDataArtistDto? artist, _) = await musicDataApiService.GetArtistAsync(artistName, null);

                if (artist is not null)
                {
                    await musicDataApiService.DownloadArtistPictureAsync(artist, artistPictureService.GetPictureFilePath(artistName), CancellationToken.None);

                    if (artistPictureService.PictureExists(artistName))
                    {
                        messenger.Send(new ArtistUpdateMessage(artistId, ActionType.Picture));

                        return EPictureSaveResult.Saved;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download the photo of artist {ArtistId} from the library health screen", artistId);
        }

        await OpenBrowserAsync(PictureSearchUrl.ForArtist(artistName));

        return EPictureSaveResult.BrowserOpened;
    }

    public string GetAlbumPicturePath(string albumPath) => albumPictureService.GetPictureFilePath(albumPath);

    public string GetArtistPicturePath(string artistName) => artistPictureService.GetPictureFilePath(artistName);

    public async Task<EPictureSaveResult> SaveDroppedAlbumPictureAsync(long albumId, string albumPath, DroppedPicture picture)
    {
        if (!AlbumFolderExists(albumPath))
            return EPictureSaveResult.FolderMissing;

        EPictureSaveResult result = await SaveDroppedPictureAsync(picture, albumPictureService.GetPictureFilePath(albumPath));

        if (result == EPictureSaveResult.Saved)
            messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Picture));

        return result;
    }

    public async Task<EPictureSaveResult> SaveDroppedArtistPictureAsync(long artistId, string artistName, DroppedPicture picture)
    {
        EPictureSaveResult result = await SaveDroppedPictureAsync(picture, artistPictureService.GetPictureFilePath(artistName));

        if (result == EPictureSaveResult.Saved)
            messenger.Send(new ArtistUpdateMessage(artistId, ActionType.Picture));

        return result;
    }

    public async Task<bool> RelocateAlbumFolderAsync(long albumId, string folder)
    {
        try
        {
            Result result = await mediator.Send(new RelocateAlbumFolderRequest(albumId, folder));

            if (result.IsFailure)
            {
                logger.LogWarning("Album {AlbumId} could not be moved to {Folder}: {Error}", albumId, folder, result.Errors.FirstOrDefault()?.Message);

                return false;
            }

            logger.LogInformation("Album {AlbumId} moved to {Folder} from the library health screen", albumId, folder);
            messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Picture));

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to move album {AlbumId} to {Folder}", albumId, folder);

            return false;
        }
    }

    private bool AlbumFolderExists(string albumPath)
    {
        if (!string.IsNullOrWhiteSpace(albumPath) && Directory.Exists(albumPath))
            return true;

        logger.LogWarning("Album folder not found: {AlbumPath}", albumPath);

        return false;
    }

    private async Task<EPictureSaveResult> SaveDroppedPictureAsync(DroppedPicture picture, string destination)
    {
        byte[]? content;

        try
        {
            content = picture.Content ?? await DownloadPictureAsync(picture.Url);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download the picture dropped from {Source} ({Url})", picture.Source, picture.Url);

            return EPictureSaveResult.DownloadFailed;
        }

        if (content is null || content.Length == 0)
        {
            logger.LogWarning("Dropped picture from {Source} is empty or could not be downloaded from {Url}", picture.Source, picture.Url);

            return EPictureSaveResult.DownloadFailed;
        }

        byte[] jpeg;

        try
        {
            jpeg = await ConvertToJpegAsync(content);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Dropped data from {Source} ({Url}) is not a picture", picture.Source, picture.Url);

            return EPictureSaveResult.NotAnImage;
        }

        try
        {
            string? folder = Path.GetDirectoryName(destination);

            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            string tempFile = destination + "." + Guid.NewGuid().ToString("n") + ".tmp";

            await File.WriteAllBytesAsync(tempFile, jpeg);
            File.Move(tempFile, destination, overwrite: true);

            logger.LogInformation("Dropped picture from {Source} saved to {Destination}", picture.Source, destination);

            return EPictureSaveResult.Saved;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save the picture dropped from {Source} to {Destination}", picture.Source, destination);

            return EPictureSaveResult.Failed;
        }
    }

    private async Task<byte[]?> DownloadPictureAsync(Uri? url)
    {
        if (url is null)
            return null;

        HttpClient client = httpClientFactory.CreateClient();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(20));
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Rok");

        using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > KMaxDroppedPictureBytes)
            return null;

        await using Stream input = await response.Content.ReadAsStreamAsync(timeout.Token);
        using MemoryStream output = new();
        byte[] buffer = new byte[81920];
        int read;

        while ((read = await input.ReadAsync(buffer, timeout.Token)) > 0)
        {
            if (output.Length + read > KMaxDroppedPictureBytes)
                return null;

            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }

    private static async Task<byte[]> ConvertToJpegAsync(byte[] content)
    {
        using InMemoryRandomAccessStream input = new();
        await input.WriteAsync(content.AsBuffer());
        input.Seek(0);

        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(input);
        double scale = Math.Min(1d, (double)KMaxPictureSide / Math.Max(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight));
        BitmapTransform transform = new()
        {
            ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale)),
            ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale)),
            InterpolationMode = BitmapInterpolationMode.Fant
        };

        using SoftwareBitmap bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);

        BitmapPropertySet options = new()
        {
            { "ImageQuality", new BitmapTypedValue(KJpegQuality, Windows.Foundation.PropertyType.Single) }
        };

        using InMemoryRandomAccessStream output = new();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, options);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();

        using Stream result = output.AsStreamForRead();
        result.Position = 0;
        using MemoryStream bytes = new();
        await result.CopyToAsync(bytes);

        return bytes.ToArray();
    }

    public async Task<bool> RecountAlbumTracksAsync(IReadOnlyList<long> albumIds)
    {
        if (!await SendRepairAsync(new RecountAlbumTracksRequest(albumIds), "album track count"))
            return false;

        foreach (long albumId in albumIds)
        {
            messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Update));
        }

        return true;
    }

    public async Task<bool> RemoveMissingPlaylistEntriesAsync(IReadOnlyList<long> playlistIds)
    {
        if (!await SendRepairAsync(new RemoveMissingPlaylistEntriesRequest(playlistIds), "playlist entries"))
            return false;

        foreach (long playlistId in playlistIds)
        {
            messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));
        }

        return true;
    }

    public async Task<int?> RemoveMissingTracksAsync(IReadOnlyList<long> trackIds)
    {
        try
        {
            Result<int> result = await mediator.Send(new RemoveMissingTracksRequest(trackIds));

            if (result.IsFailure)
            {
                logger.LogWarning("Missing tracks could not be removed: {Error}", result.Errors.FirstOrDefault()?.Message);

                return null;
            }

            logger.LogInformation("{Count} of {Requested} tracks without file removed from the library health screen", result.Value, trackIds.Count);

            if (result.Value > 0)
            {
                // Unchanged, not Stop: Stop means an import ended and the start page reacts to it.
                messenger.Send(new LibraryRefreshMessage
                {
                    ProcessState = LibraryRefreshMessage.EState.Unchanged,
                    Statistics = new ImportStatisticsDto { TracksDeleted = result.Value }
                });
            }

            return result.Value;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to remove {Count} tracks without file", trackIds.Count);

            return null;
        }
    }

    public async Task<AlbumDeletionPreviewResult> PreviewAlbumDeletionAsync(long albumId)
    {
        try
        {
            Result<AlbumDeletionPreview> result = await mediator.Send(new GetAlbumDeletionPreviewRequest(albumId));

            if (result.IsFailure)
            {
                logger.LogWarning("Deletion preview of album {AlbumId} refused: {Error}", albumId, result.Errors.FirstOrDefault()?.Message);

                return new AlbumDeletionPreviewResult(null, result.Errors.FirstOrDefault()?.Code ?? UnknownErrorCode);
            }

            return new AlbumDeletionPreviewResult(result.Value, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to preview the deletion of album {AlbumId}", albumId);

            return new AlbumDeletionPreviewResult(null, UnknownErrorCode);
        }
    }

    public async Task<AlbumDeletionResult> DeleteAlbumFilesAsync(long albumId, IReadOnlyList<DeletionTarget> targets)
    {
        try
        {
            Result<AlbumDeletionOutcome> result = await mediator.Send(new DeleteAlbumFilesRequest(albumId, targets));

            if (result.IsFailure)
            {
                logger.LogWarning("Deletion of album {AlbumId} refused: {Error}", albumId, result.Errors.FirstOrDefault()?.Message);

                return new AlbumDeletionResult(null, result.Errors.FirstOrDefault()?.Code ?? UnknownErrorCode);
            }

            AlbumDeletionOutcome outcome = result.Value;

            logger.LogInformation("Album {AlbumId} deleted from the library health screen: {Removed} tracks removed, album removed {AlbumRemoved}, {Failed} files left", albumId, outcome.RemovedTrackCount, outcome.AlbumRemoved, outcome.FailedFiles.Count);

            if (outcome.RemovedTrackCount > 0)
            {
                // Unchanged, not Stop: Stop means an import ended and the start page reacts to it.
                messenger.Send(new LibraryRefreshMessage
                {
                    ProcessState = LibraryRefreshMessage.EState.Unchanged,
                    Statistics = new ImportStatisticsDto { TracksDeleted = outcome.RemovedTrackCount, AlbumsDeleted = outcome.AlbumRemoved ? 1 : 0 }
                });
            }

            if (outcome.AlbumRemoved)
                messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Delete));

            return new AlbumDeletionResult(outcome, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to delete the files of album {AlbumId}", albumId);

            return new AlbumDeletionResult(null, UnknownErrorCode);
        }
    }

    public async Task ShowMessageAsync(string title, string message, string closeText)
    {
        FrameworkElement? root = App.MainWindow.Content as FrameworkElement;

        ContentDialog dialog = new()
        {
            XamlRoot = root?.XamlRoot ?? App.MainWindow.Content.XamlRoot,
            RequestedTheme = root?.ActualTheme ?? ElementTheme.Default,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = closeText,
            DefaultButton = ContentDialogButton.Close
        };

        _ = await dialog.ShowAsync();
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        FrameworkElement? root = App.MainWindow.Content as FrameworkElement;

        ContentDialog dialog = new()
        {
            XamlRoot = root?.XamlRoot ?? App.MainWindow.Content.XamlRoot,
            RequestedTheme = root?.ActualTheme ?? ElementTheme.Default,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Close
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public async Task EnableTagWritingAsync()
    {
        appOptions.WriteTagsEnabled = true;
        logger.LogInformation("Tag writing turned on from the library health screen");

        try
        {
            await settingsFile.SaveAsync(appOptions);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save the options after turning on tag writing");
        }
    }

    private async Task<bool> SendRepairAsync(IRequest<Result<int>> request, string repair)
    {
        try
        {
            Result<int> result = await mediator.Send(request);

            if (result.IsFailure)
            {
                logger.LogWarning("Repair of {Repair} failed: {Error}", repair, result.Errors.FirstOrDefault()?.Message);

                return false;
            }

            logger.LogInformation("Repair of {Repair} applied to {Count} rows from the library health screen", repair, result.Value);

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Repair of {Repair} failed", repair);

            return false;
        }
    }

    private async Task OpenBrowserAsync(Uri uri)
    {
        try
        {
            await Windows.System.Launcher.LaunchUriAsync(uri);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to open the browser on {Uri}", uri);
        }
    }

    public async Task<bool> MergeArtistsAsync(ArtistMergeChoice first, ArtistMergeChoice second, bool anyRenamePending)
    {
        ArtistMergeOutcome? outcome = await artistEditService.MergePairAsync(first, second, anyRenamePending);

        if (outcome is null)
            return false;

        return mergeNotifier.Publish(outcome);
    }

    public string? LastReplaceAlbumFolder => appOptions.LastReplaceAlbumFolder;

    public async Task<string?> PickRipFolderAsync(string? lastFolder)
    {
        try
        {
            Microsoft.Windows.Storage.Pickers.FolderPicker picker = new(App.MainWindow.AppWindow.Id);

            if (!string.IsNullOrWhiteSpace(lastFolder) && Directory.Exists(lastFolder))
                picker.SuggestedStartFolder = lastFolder;

            Microsoft.Windows.Storage.Pickers.PickFolderResult? result = await picker.PickSingleFolderAsync();

            return result?.Path;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to pick the folder of a rip");

            return null;
        }
    }

    public async Task SaveLastReplaceAlbumFolderAsync(string folder)
    {
        appOptions.LastReplaceAlbumFolder = folder;

        try
        {
            await settingsFile.SaveAsync(appOptions);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save the last rip folder");
        }
    }

    public async Task<AlbumReplacementPreviewResult> PreviewReplacementAsync(long albumId, string ripFolder, IReadOnlyDictionary<long, string?> forcedPairings, RipFolderContent? cachedRips, bool replaceWholeAlbum)
    {
        try
        {
            Result<AlbumReplacementPreview> result = await mediator.Send(new PreviewAlbumReplacementRequest(albumId, ripFolder, forcedPairings, cachedRips, replaceWholeAlbum));

            if (result.IsFailure)
            {
                Error? error = result.Errors.FirstOrDefault();

                logger.LogWarning("Replacement preview of album {AlbumId} refused: {Error}", albumId, error?.Message);

                return new AlbumReplacementPreviewResult(null, error?.Code ?? UnknownErrorCode, error?.Message);
            }

            return new AlbumReplacementPreviewResult(result.Value, null, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to preview the replacement of album {AlbumId}", albumId);

            return new AlbumReplacementPreviewResult(null, UnknownErrorCode, null);
        }
    }

    public async Task<AlbumReplacementApplyResult> ReplaceAlbumAsync(long albumId, string ripFolder, IReadOnlyDictionary<long, string?> forcedPairings, string? albumName, bool copyCover, string confirmedKey, bool replaceWholeAlbum)
    {
        try
        {
            Result<AlbumReplacementOutcome> result = await mediator.Send(new ReplaceAlbumFromRipRequest(albumId, ripFolder, forcedPairings, albumName, confirmedKey, copyCover, replaceWholeAlbum));

            if (result.IsFailure)
            {
                Error? error = result.Errors.FirstOrDefault();

                logger.LogWarning("Replacement of album {AlbumId} refused: {Error}", albumId, error?.Message);

                return new AlbumReplacementApplyResult(null, error?.Code ?? UnknownErrorCode, error?.Message);
            }

            logger.LogInformation("Album {AlbumId} replaced by a rip from the library health screen, {Warnings} warnings", albumId, result.Value.Warnings.Count);
            messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Update));

            return new AlbumReplacementApplyResult(result.Value, null, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to replace album {AlbumId} by a rip", albumId);

            return new AlbumReplacementApplyResult(null, UnknownErrorCode, null);
        }
    }

    public Task ShowReplaceAlbumDialogAsync(ReplaceAlbumDialogViewModel viewModel) => dialogService.ShowReplaceAlbumAsync(viewModel);

    public IDisposable WatchLibraryImportEnd(Func<Task> onEnded)
    {
        return new ImportEndWatch(messenger, () =>
        {
            if (!App.MainWindow.DispatcherQueue.TryEnqueue(() => _ = RunAfterImportAsync(onEnded)))
                logger.LogWarning("The analysis after the replacement could not be queued on the UI thread");
        });
    }

    private sealed class ImportEndWatch : IDisposable
    {
        private readonly IDisposable _subscription;
        private int _ended;

        public ImportEndWatch(IMessenger messenger, Action onEnded)
        {
            _subscription = messenger.Subscribe<LibraryRefreshMessage>(message =>
            {
                if (message.ProcessState is not (LibraryRefreshMessage.EState.Stop or LibraryRefreshMessage.EState.Cancelled))
                    return;

                if (Interlocked.Exchange(ref _ended, 1) == 1)
                    return;

                _subscription?.Dispose();
                onEnded();
            });
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _ended, 1);
            _subscription.Dispose();
        }
    }

    private async Task RunAfterImportAsync(Func<Task> onEnded)
    {
        try
        {
            await onEnded();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to run the analysis after the replacement import");
        }
    }
}