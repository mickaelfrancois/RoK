using Microsoft.Extensions.DependencyInjection;
using Rok.Services;
using Rok.ViewModels.Options;

namespace Rok.PresentationTests.ViewModels.Options;

public sealed class OptionsWiringTests : IDisposable
{
    private readonly ListWiringFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact(DisplayName = "options_view_models_resolve_from_add_logic")]
    public void OptionsServices_ResolvedByAddLogic_AreTheRealOnes()
    {
        // Arrange
        IServiceProvider services = _fixture.Provider;

        // Act
        OptionsViewModel options = services.GetRequiredService<OptionsViewModel>();
        LibrarySettingsViewModel library = services.GetRequiredService<LibrarySettingsViewModel>();
        AudioSettingsViewModel audio = services.GetRequiredService<AudioSettingsViewModel>();
        RemoteSettingsViewModel remote = services.GetRequiredService<RemoteSettingsViewModel>();
        ILibraryFolderAccess folderAccess = services.GetRequiredService<ILibraryFolderAccess>();
        IOptionsPrompts prompts = services.GetRequiredService<IOptionsPrompts>();
        AppearanceSettingsViewModel appearance = services.GetRequiredService<AppearanceSettingsViewModel>();
        IUiLanguage uiLanguage = services.GetRequiredService<IUiLanguage>();

        // Assert
        Assert.NotNull(options.Statistics);
        Assert.NotNull(library);
        Assert.NotNull(audio);
        Assert.NotNull(remote);
        Assert.IsType<LibraryFolderAccess>(folderAccess);
        Assert.IsType<OptionsPrompts>(prompts);
        Assert.NotNull(appearance);
        Assert.IsType<WindowsUiLanguage>(uiLanguage);
    }
}