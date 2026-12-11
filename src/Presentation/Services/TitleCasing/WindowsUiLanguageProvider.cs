using Windows.Globalization;

namespace Rok.Services;

/// <summary>
/// Reads the UI language negotiated by Windows. The read is deferred to the call: nothing touches WinRT at construction.
/// </summary>
public sealed class WindowsUiLanguageProvider(ILogger<WindowsUiLanguageProvider> logger) : IUiLanguageProvider
{
    public string? GetUiLanguage()
    {
        try
        {
            return ApplicationLanguages.Languages.FirstOrDefault();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unable to read the UI language.");
            return null;
        }
    }
}