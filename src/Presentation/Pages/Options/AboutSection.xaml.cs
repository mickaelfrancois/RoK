using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Rok.Pages.OptionsSections;

/// <summary>The About section of the options page.</summary>
public sealed partial class AboutSection : UserControl
{
    private readonly IStringResourceProvider _resources;
    private readonly ILogger<AboutSection> _logger;

    /// <summary>Creates the section.</summary>
    public AboutSection()
    {
        _resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();
        _logger = App.ServiceProvider.GetRequiredService<ILogger<AboutSection>>();

        Version = ReadVersion();
        VersionLabel = string.Format(CultureInfo.CurrentCulture, _resources.GetString("OptionsPageAboutVersion"), Version);
        Libraries = BuildLibraries();
        LibrariesSummary = string.Format(CultureInfo.CurrentCulture, _resources.GetString("OptionsPageAboutLibrariesCount"), Libraries.Count);

        InitializeComponent();
    }

    /// <summary>Gets the version number of the package.</summary>
    public string Version { get; }

    /// <summary>Gets the translated sentence that shows the version.</summary>
    public string VersionLabel { get; }

    /// <summary>Gets the open source libraries credited.</summary>
    public IReadOnlyList<LibraryCreditRow> Libraries { get; }

    /// <summary>Gets the translated count of credited libraries.</summary>
    public string LibrariesSummary { get; }

    private static string ReadVersion()
    {
        try
        {
            PackageVersion version = Package.Current.Id.Version;

            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }

    private static List<LibraryCreditRow> BuildLibraries()
    {
        return
        [
            new("Dapper", "Sam Saffron, Marc Gravell, Nick Craver"),
            new("DiscordRichPresence", "Lachee"),
            new("NAudio", "Mark Heath"),
            new("SoundTouch.Net", "Olli Parviainen, Olaf Woudenberg · LGPL-2.1"),
            new("TagLibSharp", "Brian Nickel, Gabriel Burt, Stephen Shaw, …"),
            new("Moq", "Daniel Cazzulino, kzu"),
            new("Serilog", string.Empty),
            new("Simple Icons", string.Empty)
        ];
    }

    private void CopyVersion_Click(object sender, RoutedEventArgs e)
    {
        DataPackage package = new();
        package.SetText(Version);
        Clipboard.SetContent(package);
    }

    private async void LinkCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string url })
            return;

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