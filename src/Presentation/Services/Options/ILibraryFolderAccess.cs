namespace Rok.Services;

/// <summary>A music folder of the library, reached through its access token.</summary>
/// <param name="Token">Access token kept in the options.</param>
/// <param name="Path">Full path of the folder; empty for a virtual folder such as the Windows music library.</param>
/// <param name="DisplayName">Name of the folder, shown when <paramref name="Path"/> is empty.</param>
public sealed record LibraryFolderInfo(string Token, string Path, string DisplayName)
{
    /// <summary>Gets the text shown for the folder: its path, or its name for a virtual folder.</summary>
    public string Label => string.IsNullOrWhiteSpace(Path) ? DisplayName : Path;
}

/// <summary>Reaches the folders of the library: token resolution, folder picker and token revocation.</summary>
public interface ILibraryFolderAccess
{
    /// <summary>Resolves a token into its folder.</summary>
    /// <param name="token">The access token.</param>
    /// <returns>The folder, or <see langword="null"/> when the token is no longer valid.</returns>
    Task<LibraryFolderInfo?> ResolveAsync(string token);

    /// <summary>Opens the folder picker. An access token is created only when <paramref name="accept"/> agrees.</summary>
    /// <param name="accept">Receives the picked path; returns <see langword="false"/> to refuse it.</param>
    /// <returns>The accepted folder, or <see langword="null"/> when the user cancelled or the path was refused.</returns>
    Task<LibraryFolderInfo?> PickAsync(Func<string, bool> accept);

    /// <summary>Releases the access token of a folder removed from the library.</summary>
    /// <param name="token">The access token.</param>
    void Revoke(string token);
}