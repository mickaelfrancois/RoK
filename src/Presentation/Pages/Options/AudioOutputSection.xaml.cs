using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Options;

namespace Rok.Pages.OptionsSections;

/// <summary>The AudioOutput section of the options page.</summary>
public sealed partial class AudioOutputSection : UserControl
{
    /// <summary>Creates the section.</summary>
    public AudioOutputSection()
    {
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

    private InfoBarSeverity ToSeverity(EOutputStatusSeverity severity)
    {
        return severity == EOutputStatusSeverity.Warning ? InfoBarSeverity.Warning : InfoBarSeverity.Informational;
    }
}