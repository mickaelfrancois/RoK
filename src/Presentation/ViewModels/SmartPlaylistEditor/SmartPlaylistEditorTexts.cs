namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>Localized texts of the editor page that no ViewModel item owns.</summary>
/// <param name="resources">Source of the localized strings.</param>
public sealed class SmartPlaylistEditorTexts(IStringResourceProvider resources)
{
    public string TemplatesTitle => resources.GetString(SmartPlaylistTextKeys.TemplatesTitle);

    public string TemplatesIntro => resources.GetString(SmartPlaylistTextKeys.TemplatesIntro);

    public string TemplatesNothingSaved => resources.GetString(SmartPlaylistTextKeys.TemplatesNothingSaved);

    public string KickerNew => resources.GetString(SmartPlaylistTextKeys.KickerNew);

    public string KickerEdit => resources.GetString(SmartPlaylistTextKeys.KickerEdit);

    public string NameLabel => resources.GetString(SmartPlaylistTextKeys.NameLabel);

    public string MatchAll => resources.GetString(SmartPlaylistTextKeys.MatchAll);

    public string Keep => resources.GetString(SmartPlaylistTextKeys.Keep);

    public string KeepTotalSuffix => resources.GetString(SmartPlaylistTextKeys.KeepTotalSuffix);

    public string BackToSimple => resources.GetString(SmartPlaylistTextKeys.BackToSimple);

    public string BackToSimpleHint => resources.GetString(SmartPlaylistTextKeys.BackToSimpleHint);

    public string AddSelectionButton => resources.GetString(SmartPlaylistTextKeys.AddSelectionButton);

    public string TracksTaking => resources.GetString(SmartPlaylistTextKeys.TracksTaking);

    public string RefreshOnPlay => resources.GetString(SmartPlaylistTextKeys.RefreshOnPlay);

    public string RefreshOnPlayHint => resources.GetString(SmartPlaylistTextKeys.RefreshOnPlayHint);

    public string AddSelection => resources.GetString(SmartPlaylistTextKeys.AddSelection);

    public string PreviewTitle => resources.GetString(SmartPlaylistTextKeys.PreviewTitle);

    public string PreviewReroll => resources.GetString(SmartPlaylistTextKeys.PreviewReroll);

    public string CreateHint => resources.GetString(SmartPlaylistTextKeys.CreateHint);

    public string Create => resources.GetString(SmartPlaylistTextKeys.Create);

    public string Save => resources.GetString(SmartPlaylistTextKeys.Save);

    public string Cancel => resources.GetString(SmartPlaylistTextKeys.Cancel);

    public string Unsaved => resources.GetString(SmartPlaylistTextKeys.Unsaved);
}