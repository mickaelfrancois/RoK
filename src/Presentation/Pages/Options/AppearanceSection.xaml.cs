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

        string systemLabel = string.Format(_resources.GetString("OptionsPageAppearanceLanguageSystem"), NativeNames[ResolveWindowsLanguage()]);

        LanguageChoices =
        [
            .. AppearanceSettingsViewModel.LanguageCodes.Select(code => new LanguageChoice(
                code,
                code == AppearanceSettingsViewModel.SystemLanguage ? systemLabel : NativeNames[code])),
        ];

        InitializeComponent();
    }

    private static IReadOnlyDictionary<string, string> NativeNames { get; } = new Dictionary<string, string>
    {
        ["en-US"] = "English",
        ["fr-FR"] = "Français",
        ["es-ES"] = "Español",
        ["uk-UA"] = "Українська",
    };

    private static string ResolveWindowsLanguage()
    {
        foreach (string tag in Windows.System.UserProfile.GlobalizationPreferences.Languages)
        {
            string primary = tag.Split('-')[0];
            string? match = NativeNames.Keys.FirstOrDefault(code => code.StartsWith(primary + "-", StringComparison.OrdinalIgnoreCase));

            if (match is not null)
                return match;
        }

        return "en-US";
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