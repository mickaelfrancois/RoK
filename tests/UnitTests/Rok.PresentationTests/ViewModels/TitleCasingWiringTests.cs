using Microsoft.Extensions.DependencyInjection;
using Rok.Services;

namespace Rok.PresentationTests.ViewModels;

public sealed class TitleCasingWiringTests : IDisposable
{
    private readonly ListWiringFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IServiceProvider Services => _fixture.Provider;

    [Fact(DisplayName = "the_title_casing_service_is_registered_as_a_single_real_instance")]
    public void TitleCasingService_ResolvedByAddLogic_IsTheRealSingleton()
    {
        // Arrange
        // Act
        ITitleCasingService first = Services.GetRequiredService<ITitleCasingService>();
        ITitleCasingService second = Services.GetRequiredService<ITitleCasingService>();

        // Assert
        Assert.IsType<TitleCasingService>(first);
        Assert.Same(first, second);
    }

    [Fact(DisplayName = "the_ui_language_provider_is_registered_as_the_windows_one")]
    public void UiLanguageProvider_ResolvedByAddLogic_IsTheWindowsOne()
    {
        // Arrange
        // Act
        IUiLanguageProvider provider = Services.GetRequiredService<IUiLanguageProvider>();

        // Assert
        Assert.IsType<WindowsUiLanguageProvider>(provider);
    }
}