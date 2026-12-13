using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Options;
using Windows.System;

namespace Rok.Pages.OptionsSections;

/// <summary>The Remote control and integrations section of the options page.</summary>
public sealed partial class RemoteSection : UserControl
{
    private readonly IStringResourceProvider _resources;
    private readonly ILogger<RemoteSection> _logger;

    /// <summary>Creates the section.</summary>
    public RemoteSection()
    {
        _resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();
        _logger = App.ServiceProvider.GetRequiredService<ILogger<RemoteSection>>();

        InitializeComponent();
    }

    /// <summary>Raised when the user opens the keyboard shortcuts sub page.</summary>
    public event EventHandler? ShortcutsRequested;

    /// <summary>Gets the rows of the web API reference.</summary>
    public IReadOnlyList<ApiRouteRow> ApiRows { get; private set; } = [];

    /// <summary>Gets the rows of the command line reference.</summary>
    public IReadOnlyList<CommandLineRow> CommandRows { get; private set; } = [];

    /// <summary>Gets or sets the view model shown. Set it right after the section is created.</summary>
    public RemoteSettingsViewModel? ViewModel
    {
        get;
        set
        {
            if (field is not null)
                field.PropertyChanged -= ViewModel_PropertyChanged;

            field = value;

            if (value is not null)
            {
                value.PropertyChanged += ViewModel_PropertyChanged;
                BuildRows(value);
            }

            Bindings.Update();
        }
    }

    private void BuildRows(RemoteSettingsViewModel viewModel)
    {
        ApiRows = viewModel.ApiRoutes
            .Select(route => new ApiRouteRow(
                $"{route.Method} {route.Path}",
                _resources.GetString(route.DescriptionKey),
                route.TestPath,
                viewModel.CanTest))
            .ToList();

        CommandRows = viewModel.CommandLineEntries
            .Select(entry => new CommandLineRow(entry.Command, _resources.GetString(entry.DescriptionKey)))
            .ToList();
    }

    private string FormatReferenceSummary(int count)
    {
        return string.Format(CultureInfo.CurrentCulture, _resources.GetString("OptionsPageRemoteReferenceSummary"), count);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RemoteSettingsViewModel.CanTest) || ViewModel is not { } viewModel)
            return;

        foreach (ApiRouteRow row in ApiRows)
            row.CanTest = viewModel.CanTest;
    }

    private async void TestAddress_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
            return;

        await OpenAsync(viewModel.TestUrl);
    }

    private async void TestRoute_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || sender is not Button { Tag: string path })
            return;

        await OpenAsync(viewModel.BuildTestUrl(path));
    }

    private void ShortcutsCard_Click(object sender, RoutedEventArgs e)
    {
        ShortcutsRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task OpenAsync(string url)
    {
        try
        {
            await Launcher.LaunchUriAsync(new Uri(url));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to open {Url}", url);
        }
    }
}