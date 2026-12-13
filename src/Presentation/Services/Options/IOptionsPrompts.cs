namespace Rok.Services;

/// <summary>The confirmations asked by the options page. The default answer of every dialog is to cancel.</summary>
public interface IOptionsPrompts
{
    /// <summary>Asks to confirm the removal of a folder from the library.</summary>
    /// <param name="path">The folder, as shown in the list.</param>
    /// <returns><see langword="true"/> when the user confirmed.</returns>
    Task<bool> ConfirmRemoveFolderAsync(string path);

    /// <summary>Asks to confirm the reset of every listen count.</summary>
    /// <returns><see langword="true"/> when the user confirmed.</returns>
    Task<bool> ConfirmResetListenCountsAsync();
}