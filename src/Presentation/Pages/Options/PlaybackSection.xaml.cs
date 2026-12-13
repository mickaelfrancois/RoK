using System.Globalization;
using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Options;

namespace Rok.Pages.OptionsSections;

/// <summary>The Playback section of the options page.</summary>
public sealed partial class PlaybackSection : UserControl
{
    private readonly IStringResourceProvider _resources;

    /// <summary>Creates the section.</summary>
    public PlaybackSection()
    {
        _resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();

        InitializeComponent();
    }

    /// <summary>Gets or sets the view model shown. Set it right after the section is created.</summary>
    public AudioSettingsViewModel? ViewModel
    {
        get;
        set
        {
            field = value;
            Bindings.Update();
        }
    }

    private string FormatSeconds(double seconds)
    {
        return string.Format(CultureInfo.CurrentCulture, _resources.GetString("OptionsPagePlaybackSecondsFormat"), seconds);
    }

    private string FormatDecibels(double decibels)
    {
        return string.Format(CultureInfo.CurrentCulture, "{0:+0.#;-0.#;0} dB", decibels);
    }
}