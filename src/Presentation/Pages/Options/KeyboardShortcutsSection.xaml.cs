using Microsoft.UI.Xaml.Controls;

namespace Rok.Pages.OptionsSections;

/// <summary>The keyboard shortcuts sub page of the Remote control and integrations section.</summary>
public sealed partial class KeyboardShortcutsSection : UserControl
{
    /// <summary>Creates the sub page.</summary>
    public KeyboardShortcutsSection()
    {
        InitializeComponent();

        IStringResourceProvider resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();

        Breadcrumb.ItemsSource = new[]
        {
            resources.GetString("OptionsPageBreadcrumbRemote"),
            resources.GetString("OptionsPageBreadcrumbShortcuts")
        };
    }

    /// <summary>Raised when the user goes back to the Remote control and integrations section.</summary>
    public event EventHandler? ParentRequested;

    private void Breadcrumb_ItemClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Index == 0)
            ParentRequested?.Invoke(this, EventArgs.Empty);
    }
}