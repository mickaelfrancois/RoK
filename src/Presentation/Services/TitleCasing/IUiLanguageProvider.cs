namespace Rok.Services;

/// <summary>
/// Provides the language the UI is displayed in.
/// </summary>
public interface IUiLanguageProvider
{
    /// <summary>
    /// Returns the language negotiated for the UI (a BCP-47 tag such as <c>fr-FR</c>), or <c>null</c> when unknown.
    /// </summary>
    string? GetUiLanguage();
}