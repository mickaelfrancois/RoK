using CommunityToolkit.Mvvm.ComponentModel;
using Rok.Services;
using Rok.Shared.Enums;

namespace Rok.ViewModels.Options;

/// <summary>
/// Drives the appearance section of the options: theme, display language and title casing.
/// It holds no UI type and reads no resource, so it can be created and tested without a window.
/// </summary>
public sealed class AppearanceSettingsViewModel : ObservableObject
{
    /// <summary>The code that follows the Windows language.</summary>
    public const string SystemLanguage = "System";

    private readonly IAppOptions _options;
    private readonly IUiLanguage _uiLanguage;
    private readonly ITitleCasingService _titleCasingService;
    private readonly TitleCasingSelection _titleCasing;

    /// <summary>Initializes a new instance of the <see cref="AppearanceSettingsViewModel"/> class.</summary>
    /// <param name="options">Application options.</param>
    /// <param name="uiLanguage">Applies the display language.</param>
    /// <param name="titleCasingService">Title casing service, refreshed after a language change.</param>
    public AppearanceSettingsViewModel(IAppOptions options, IUiLanguage uiLanguage, ITitleCasingService titleCasingService)
    {
        _options = Guard.NotNull(options);
        _uiLanguage = Guard.NotNull(uiLanguage);
        _titleCasingService = Guard.NotNull(titleCasingService);
        _titleCasing = new TitleCasingSelection(_options, _titleCasingService);
    }

    /// <summary>Gets the language codes offered, in display order.</summary>
    public static IReadOnlyList<string> LanguageCodes { get; } = [SystemLanguage, "en-US", "fr-FR", "es-ES", "uk-UA"];

    /// <summary>Gets or sets the theme as the name of an <see cref="AppTheme"/> value.</summary>
    public string Theme
    {
        get => _options.Theme.ToString();
        set
        {
            if (!Enum.TryParse(value, out AppTheme theme) || theme == _options.Theme)
                return;

            _options.Theme = theme;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets the language code; <see cref="SystemLanguage"/> follows Windows.</summary>
    public string Language
    {
        get => _options.Language ?? SystemLanguage;
        set
        {
            if (string.IsNullOrEmpty(value) || value == Language)
                return;

            string? stored = value == SystemLanguage ? null : value;

            _options.Language = stored;
            _uiLanguage.Apply(stored);
            _titleCasingService.Refresh();
            OnPropertyChanged();
            OnPropertyChanged(nameof(TitleCasingIndex));
        }
    }

    /// <summary>Gets or sets the index of the effective title casing: 0 as tagged, 1 sentence case, 2 title case.</summary>
    public int TitleCasingIndex
    {
        get => _titleCasing.SelectedIndex;
        set
        {
            _titleCasing.SelectedIndex = value;
            OnPropertyChanged();
        }
    }
}