namespace Rok.Services;

/// <summary>Opens URIs through <see cref="Windows.System.Launcher"/>.</summary>
public sealed class ExternalUriLauncher : IExternalUriLauncher
{
    /// <inheritdoc />
    public async Task<bool> LaunchAsync(Uri uri) => await Windows.System.Launcher.LaunchUriAsync(uri);
}