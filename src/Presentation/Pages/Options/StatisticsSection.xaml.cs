using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Statistics;

namespace Rok.Pages.OptionsSections;

/// <summary>The statistics tool of the options page.</summary>
public sealed partial class StatisticsSection : UserControl
{
    /// <summary>Creates the section.</summary>
    public StatisticsSection()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the view model shown. Set it right after the section is created.</summary>
    public StatisticsViewModel? ViewModel
    {
        get;
        set
        {
            field = value;
            Bindings.Update();
        }
    }
}