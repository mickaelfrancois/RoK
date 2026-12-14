using Moq;
using Rok.Application.Options;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Options;

namespace Rok.PresentationTests.ViewModels.Options;

public class AppearanceSettingsViewModelTests
{
    private readonly AppOptions _options = new();
    private readonly Mock<IUiLanguage> _uiLanguage = new();
    private readonly Mock<ITitleCasingService> _titleCasing = new();

    private AppearanceSettingsViewModel BuildSut() => new(_options, _uiLanguage.Object, _titleCasing.Object);

    [Fact(DisplayName = "when_setting_a_theme_name_then_the_option_is_stored")]
    public void Theme_SetDark_StoresOption()
    {
        // Arrange
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.Theme = "Dark";

        // Assert
        Assert.Equal(AppTheme.Dark, _options.Theme);
        Assert.Equal("Dark", sut.Theme);
    }

    [Fact(DisplayName = "when_setting_an_unknown_theme_then_the_option_is_kept")]
    public void Theme_SetUnknown_KeepsOption()
    {
        // Arrange
        _options.Theme = AppTheme.Light;
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.Theme = "Purple";

        // Assert
        Assert.Equal(AppTheme.Light, _options.Theme);
    }

    [Fact(DisplayName = "when_language_is_not_set_then_the_system_code_is_returned")]
    public void Language_NotSet_ReturnsSystem()
    {
        // Arrange
        _options.Language = null;
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        string language = sut.Language;

        // Assert
        Assert.Equal(AppearanceSettingsViewModel.SystemLanguage, language);
    }

    [Fact(DisplayName = "when_choosing_a_language_then_it_is_stored_applied_and_casing_refreshed")]
    public void Language_SetFrench_StoresAppliesAndRefreshes()
    {
        // Arrange
        AppearanceSettingsViewModel sut = BuildSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.Language = "fr-FR";

        // Assert
        Assert.Equal("fr-FR", _options.Language);
        _uiLanguage.Verify(l => l.Apply("fr-FR"), Times.Once);
        _titleCasing.Verify(t => t.Refresh(), Times.Once);
        Assert.Contains(nameof(AppearanceSettingsViewModel.TitleCasingIndex), changed);
    }

    [Fact(DisplayName = "when_choosing_the_windows_language_then_the_option_is_cleared")]
    public void Language_SetSystem_ClearsOptionAndOverride()
    {
        // Arrange
        _options.Language = "es-ES";
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.Language = AppearanceSettingsViewModel.SystemLanguage;

        // Assert
        Assert.Null(_options.Language);
        _uiLanguage.Verify(l => l.Apply(null), Times.Once);
    }

    [Fact(DisplayName = "when_choosing_the_current_language_then_nothing_happens")]
    public void Language_SetSame_DoesNothing()
    {
        // Arrange
        _options.Language = "fr-FR";
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.Language = "fr-FR";

        // Assert
        _uiLanguage.Verify(l => l.Apply(It.IsAny<string?>()), Times.Never);
        _titleCasing.Verify(t => t.Refresh(), Times.Never);
    }

    [Theory(DisplayName = "when_reading_the_language_index_then_it_points_to_the_stored_language")]
    [InlineData(null, 0)]
    [InlineData("fr-FR", 2)]
    [InlineData("de-DE", 0)]
    public void LanguageIndex_Get_PointsToStoredLanguage(string? stored, int expected)
    {
        // Arrange
        _options.Language = stored;
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        int index = sut.LanguageIndex;

        // Assert
        Assert.Equal(expected, index);
    }

    [Fact(DisplayName = "when_selecting_a_language_by_index_then_it_is_stored_and_notified")]
    public void LanguageIndex_SetSpanish_StoresAndNotifies()
    {
        // Arrange
        AppearanceSettingsViewModel sut = BuildSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.LanguageIndex = 3;

        // Assert
        Assert.Equal("es-ES", _options.Language);
        Assert.Contains(nameof(AppearanceSettingsViewModel.LanguageIndex), changed);
    }

    [Fact(DisplayName = "when_selecting_an_index_out_of_range_then_the_language_is_kept")]
    public void LanguageIndex_SetOutOfRange_KeepsLanguage()
    {
        // Arrange
        _options.Language = "fr-FR";
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.LanguageIndex = -1;

        // Assert
        Assert.Equal("fr-FR", _options.Language);
        _uiLanguage.Verify(l => l.Apply(It.IsAny<string?>()), Times.Never);
    }

    [Fact(DisplayName = "when_choosing_a_casing_then_the_option_is_stored")]
    public void TitleCasingIndex_SetTitleCase_StoresOption()
    {
        // Arrange
        _titleCasing.SetupGet(t => t.Mode).Returns(ETitleCasing.AsTagged);
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.TitleCasingIndex = (int)ETitleCasing.TitleCase;

        // Assert
        Assert.Equal(ETitleCasing.TitleCase, _options.TitleCasing);
    }

    [Theory(DisplayName = "new_badge_days_cannot_go_below_one")]
    [InlineData(0)]
    [InlineData(-5)]
    public void RecentDays_BelowOne_BecomesOne(double value)
    {
        // Arrange
        _options.AlbumRecentThresholdDays = 30;
        _options.ArtistRecentThresholdDays = 30;
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.AlbumRecentDays = value;
        sut.ArtistRecentDays = value;

        // Assert
        Assert.Equal(1, _options.AlbumRecentThresholdDays);
        Assert.Equal(1, _options.ArtistRecentThresholdDays);
    }

    [Fact(DisplayName = "new_badge_days_nan_keeps_current_value")]
    public void RecentDays_NaN_KeepsCurrentValue()
    {
        // Arrange
        _options.AlbumRecentThresholdDays = 30;
        _options.ArtistRecentThresholdDays = 14;
        AppearanceSettingsViewModel sut = BuildSut();

        // Act
        sut.AlbumRecentDays = double.NaN;
        sut.ArtistRecentDays = double.NaN;

        // Assert
        Assert.Equal(30, _options.AlbumRecentThresholdDays);
        Assert.Equal(14, _options.ArtistRecentThresholdDays);
    }

    [Fact(DisplayName = "new_badge_days_nan_raises_property_changed_so_the_field_shows_the_kept_value")]
    public void RecentDays_NaN_RaisesPropertyChanged()
    {
        // Arrange
        _options.AlbumRecentThresholdDays = 30;
        _options.ArtistRecentThresholdDays = 14;
        AppearanceSettingsViewModel sut = BuildSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.AlbumRecentDays = double.NaN;
        sut.ArtistRecentDays = double.NaN;

        // Assert
        Assert.Contains(nameof(AppearanceSettingsViewModel.AlbumRecentDays), changed);
        Assert.Contains(nameof(AppearanceSettingsViewModel.ArtistRecentDays), changed);
        Assert.Equal(30, sut.AlbumRecentDays);
        Assert.Equal(14, sut.ArtistRecentDays);
    }
}