using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Options;

namespace Rok.Pages.OptionsSections;

/// <summary>The Appearance section of the options page.</summary>
public sealed partial class AppearanceSection : UserControl
{
    private readonly IStringResourceProvider _resources;

    /// <summary>Creates the section.</summary>
    public AppearanceSection()
    {
        _resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();

        LanguageChoices =
        [
            new LanguageChoice(AppearanceSettingsViewModel.SystemLanguage, _resources.GetString("OptionsPageAppearanceLanguageSystem")),
            new LanguageChoice("en-US", "English"),
            new LanguageChoice("fr-FR", "Français"),
            new LanguageChoice("es-ES", "Español"),
            new LanguageChoice("uk-UA", "Українська"),
        ];

        InitializeComponent();
    }

    /// <summary>Gets the languages offered, with the text shown for each.</summary>
    public IReadOnlyList<LanguageChoice> LanguageChoices { get; }

    /// <summary>Gets or sets the view model shown. Set it right after the section is created.</summary>
    public AppearanceSettingsViewModel? ViewModel
    {
        get;
        set
        {
            field = value;
            Bindings.Update();
        }
    }

    private string FormatCasing(int index)
    {
        string key = index switch
        {
            1 => "OptionsPageAppearanceCasingSummarySentence",
            2 => "OptionsPageAppearanceCasingSummaryTitle",
            _ => "OptionsPageAppearanceCasingSummaryAsTagged",
        };

        return _resources.GetString(key);
    }
}