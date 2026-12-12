namespace Rok.Services;

/// <summary>Opens a URI in the default external application (the browser for web links).</summary>
public interface IExternalUriLauncher
{
    /// <summary>Opens a URI.</summary>
    /// <param name="uri">URI to open.</param>
    /// <returns><see langword="true"/> when the URI was opened.</returns>
    Task<bool> LaunchAsync(Uri uri);
}