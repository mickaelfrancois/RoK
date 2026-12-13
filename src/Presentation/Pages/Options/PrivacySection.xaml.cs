using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Options;
using Windows.Storage;
using Windows.System;

namespace Rok.Pages.OptionsSections;

/// <summary>The Privacy section of the options page.</summary>
public sealed partial class PrivacySection : UserControl
{
    private readonly ILogger<PrivacySection> _logger;

    /// <summary>Creates the section.</summary>
    public PrivacySection()
    {
        _logger = App.ServiceProvider.GetRequiredService<ILogger<PrivacySection>>();
        Options = App.ServiceProvider.GetRequiredService<IAppOptions>();

        InitializeComponent();
    }

    /// <summary>Gets the application options bound to the telemetry switch.</summary>
    public IAppOptions Options { get; }

    /// <summary>Gets or sets the view model that resets the listen counts. Set it right after the section is created.</summary>
    public OptionsViewModel? ViewModel { get; set; }

    private async void LogsCard_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await Launcher.LaunchFolderAsync(ApplicationData.Current.LocalFolder);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to open the logs folder");
        }
    }

    private async void ResetListens_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
            return;

        try
        {
            await viewModel.ResetListenCountsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to reset the listen counts");
        }
    }
}