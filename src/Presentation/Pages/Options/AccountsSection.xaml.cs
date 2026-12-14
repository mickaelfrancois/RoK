using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Scrobbling;

namespace Rok.Pages.OptionsSections;

/// <summary>The Accounts and services section of the options page.</summary>
public sealed partial class AccountsSection : UserControl
{
    private readonly IStringResourceProvider _resources;

    /// <summary>Creates the section.</summary>
    public AccountsSection()
    {
        _resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();
        Options = App.ServiceProvider.GetRequiredService<IAppOptions>();

        InitializeComponent();
    }

    /// <summary>Gets the application options bound to the plain switches of the section.</summary>
    public IAppOptions Options { get; }

    /// <summary>Gets or sets the scrobbling view model shown. Set it right after the section is created.</summary>
    public ScrobblingSettingsViewModel? ViewModel
    {
        get;
        set
        {
            field = value;
            Bindings.Update();
        }
    }

    private string FormatListenBrainzDescription(bool isConnected, bool reconnectRequired, string? userName)
    {
        if (isConnected)
            return string.Format(CultureInfo.CurrentCulture, _resources.GetString("OptionsPageAccountsListenBrainzConnected"), userName);

        return _resources.GetString(reconnectRequired
            ? "OptionsPageAccountsListenBrainzReconnect"
            : "OptionsPageAccountsListenBrainzDisconnected");
    }

    private void ConnectListenBrainzButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
            return;

        string token = ListenBrainzTokenBox.Password;
        ListenBrainzTokenBox.Password = string.Empty;
        viewModel.ConnectListenBrainzCommand.Execute(token);
    }
}