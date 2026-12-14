using Windows.Globalization;

namespace Rok.Services;

/// <summary>Applies the display language through the Windows primary language override.</summary>
public sealed class WindowsUiLanguage : IUiLanguage
{
    /// <inheritdoc />
    public void Apply(string? language)
    {
        ApplicationLanguages.PrimaryLanguageOverride = language ?? string.Empty;
    }
}