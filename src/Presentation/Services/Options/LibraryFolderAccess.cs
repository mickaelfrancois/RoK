using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Rok.Services;

public sealed class LibraryFolderAccess(ILogger<LibraryFolderAccess> logger) : ILibraryFolderAccess
{
    public async Task<LibraryFolderInfo?> ResolveAsync(string token)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(token) || !StorageApplicationPermissions.FutureAccessList.ContainsItem(token))
                return null;

            StorageFolder folder = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(token);

            return new LibraryFolderInfo(token, folder.Path ?? string.Empty, folder.DisplayName ?? string.Empty);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to resolve the library folder of token {Token}", token);

            return null;
        }
    }

    public async Task<LibraryFolderInfo?> PickAsync(Func<string, bool> accept)
    {
        FolderPicker folderPicker = new()
        {
            ViewMode = PickerViewMode.List,
            SuggestedStartLocation = PickerLocationId.MusicLibrary
        };

        InitializeWithWindow.Initialize(folderPicker, App.MainWindowHandle);

        StorageFolder? folder;

        try
        {
            folder = await folderPicker.PickSingleFolderAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The folder picker failed");

            return null;
        }

        if (folder is null || !accept(folder.Path ?? string.Empty))
            return null;

        string token = StorageApplicationPermissions.FutureAccessList.Add(folder);

        return new LibraryFolderInfo(token, folder.Path ?? string.Empty, folder.DisplayName ?? string.Empty);
    }

    public void Revoke(string token)
    {
        try
        {
            if (StorageApplicationPermissions.FutureAccessList.ContainsItem(token))
                StorageApplicationPermissions.FutureAccessList.Remove(token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to revoke the access token {Token}", token);
        }
    }
}