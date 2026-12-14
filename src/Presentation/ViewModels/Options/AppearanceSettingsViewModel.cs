using CommunityToolkit.Mvvm.ComponentModel;
using Rok.Services;
using Rok.Shared.Enums;

namespace Rok.ViewModels.Options;

/// <summary>
/// Drives the appearance section of the options: theme, display language, title casing, the "New" badge thresholds and the artists without album.
/// It holds no UI type and reads no resource, so it can be created and tested without a window.
/// </summary>
public sealed class AppearanceSettingsViewModel : ObservableObject
{
    /// <summary>The code that follows the Windows language.</summary>
    public const string SystemLanguage = "System";

    /// <summary>The smallest number of days an item stays "New".</summary>
    public const int MinRecentDays = 1;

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
            OnPropertyChanged(nameof(LanguageIndex));
            OnPropertyChanged(nameof(TitleCasingIndex));
        }
    }

    /// <summary>Gets or sets the position of <see cref="Language"/> in <see cref="LanguageCodes"/>; an unknown code reads as the Windows language.</summary>
    public int LanguageIndex
    {
        get
        {
            for (int index = 0; index < LanguageCodes.Count; index++)
            {
                if (LanguageCodes[index] == Language)
                    return index;
            }

            return 0;
        }
        set
        {
            if (value < 0 || value >= LanguageCodes.Count)
                return;

            Language = LanguageCodes[value];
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

    /// <summary>Gets or sets the number of days an album stays "New"; an empty field keeps the value, a value below 1 becomes 1.</summary>
    public double AlbumRecentDays
    {
        get => _options.AlbumRecentThresholdDays;
        set
        {
            if (!TryNormalizeDays(value, out int days) || _options.AlbumRecentThresholdDays == days)
            {
                OnPropertyChanged();

                return;
            }

            _options.AlbumRecentThresholdDays = days;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets the number of days an artist stays "New"; an empty field keeps the value, a value below 1 becomes 1.</summary>
    public double ArtistRecentDays
    {
        get => _options.ArtistRecentThresholdDays;
        set
        {
            if (!TryNormalizeDays(value, out int days) || _options.ArtistRecentThresholdDays == days)
            {
                OnPropertyChanged();

                return;
            }

            _options.ArtistRecentThresholdDays = days;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets a value indicating whether the artist list hides the artists that have no album.</summary>
    public bool HideArtistsWithoutAlbum
    {
        get => _options.HideArtistsWithoutAlbum;
        set
        {
            if (_options.HideArtistsWithoutAlbum == value)
                return;

            _options.HideArtistsWithoutAlbum = value;
            OnPropertyChanged();
        }
    }

    private static bool TryNormalizeDays(double value, out int days)
    {
        days = MinRecentDays;

        if (double.IsNaN(value))
            return false;

        days = (int)Math.Clamp(Math.Round(value), MinRecentDays, int.MaxValue);

        return true;
    }
}