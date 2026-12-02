using System.IO;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Player;
using Rok.ViewModels.Album.Services;
using Rok.ViewModels.Artist.Services;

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
    IMessenger messenger,
    ILogger<LibraryHealthActions> logger) : ILibraryHealthActions
{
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

    public async Task<bool> AddAlbumPictureAsync(long albumId, string albumPath)
    {
        BitmapImage? picture = await albumPictureService.SelectAndSavePictureAsync(albumPath);

        if (picture is null)
            return false;

        messenger.Send(new AlbumUpdateMessage(albumId, ActionType.Picture));

        return true;
    }

    public async Task<bool> AddArtistPictureAsync(long artistId, string artistName)
    {
        BitmapImage? picture = await artistPictureService.SelectAndSavePictureAsync(artistName);

        if (picture is null)
            return false;

        messenger.Send(new ArtistUpdateMessage(artistId, ActionType.Picture));

        return true;
    }

    public async Task<bool> MergeArtistsAsync(ArtistMergeChoice first, ArtistMergeChoice second, bool anyRenamePending)
    {
        ArtistMergeOutcome? outcome = await artistEditService.MergePairAsync(first, second, anyRenamePending);

        if (outcome is null)
            return false;

        return mergeNotifier.Publish(outcome);
    }
}