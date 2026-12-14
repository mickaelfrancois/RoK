using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Controls;

namespace Rok.Services;

public sealed class OptionsPrompts(IStringResourceProvider resources, ILogger<OptionsPrompts> logger) : IOptionsPrompts
{
    public Task<bool> ConfirmRemoveFolderAsync(string path)
    {
        string message = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            resources.GetString("OptionsPageRemoveFolderMessage"),
            path);

        return ConfirmAsync(resources.GetString("OptionsPageRemoveFolderTitle"), message, resources.GetString("YesButton"));
    }

    public Task<bool> ConfirmResetListenCountsAsync()
        => ConfirmAsync(
            resources.GetString("OptionsPageResetListenCountsTitle"),
            resources.GetString("OptionsPageResetListenCountsMessage"),
            resources.GetString("OptionsPageResetListenCountsConfirm"));

    private async Task<bool> ConfirmAsync(string title, string message, string confirmText)
    {
        ContentDialog dialog = new()
        {
            XamlRoot = App.MainWindow.Content.XamlRoot,
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            CloseButtonText = resources.GetString("CancelButton"),
            DefaultButton = ContentDialogButton.Close
        };

        try
        {
            ContentDialogResult result = await dialog.ShowAsync();

            return result == ContentDialogResult.Primary;
        }
        catch (COMException ex)
        {
            logger.LogWarning(ex, "Unable to show the confirmation dialog {Title}; treated as cancelled", title);

            return false;
        }
    }
}