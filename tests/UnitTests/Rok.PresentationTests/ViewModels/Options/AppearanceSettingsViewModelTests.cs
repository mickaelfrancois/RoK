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
}