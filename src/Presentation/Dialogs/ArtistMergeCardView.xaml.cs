using System.Globalization;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rok.Application.Features.Artists.Merge;

namespace Rok.Dialogs;

/// <summary>One of the two artists of the merge dialog, with the values the merge loses dimmed.</summary>
public sealed partial class ArtistMergeCardView : UserControl
{
    private const double LostOpacity = 0.45;

    private string _automationPrefix = string.Empty;

    /// <summary>Creates the view.</summary>
    public ArtistMergeCardView()
    {
        this.InitializeComponent();
    }

    /// <summary>Sets the prefix of the automation ids of the interactive controls, so that both columns stay unique.</summary>
    public string AutomationPrefix
    {
        get => _automationPrefix;
        set
        {
            _automationPrefix = value;
            AutomationProperties.SetAutomationId(MusicBrainzLink, $"{value}MusicBrainzLink");
        }
    }

    /// <summary>Shows only the name, while the preview loads or when it failed.</summary>
    /// <param name="name">Name of the artist.</param>
    public void Reset(string name)
    {
        NameText.Text = name;
        NameText.Opacity = 1;
        PictureImage.Source = null;
        PictureImage.Visibility = Visibility.Collapsed;
        PicturePlaceholder.Visibility = Visibility.Visible;
        PictureFrame.Opacity = 1;
        OfficialNamePanel.Visibility = Visibility.Collapsed;
        BiographyNameBadge.Visibility = Visibility.Collapsed;

        SetText(CountsText, null, true);
        SetText(AlbumsText, null, true);
        SetText(GenreText, null, true);
        SetText(CountryText, null, true);
        SetText(FormedYearText, null, true);
        SetText(LifeYearsText, null, true);
        SetText(BiographyText, null, true);
        ToolTipService.SetToolTip(BiographyText, null);
        MusicBrainzLink.Visibility = Visibility.Collapsed;
        NotEnrichedText.Visibility = Visibility.Collapsed;
    }

    /// <summary>Shows the artist.</summary>
    /// <param name="column">The artist and which of its values the merge keeps.</param>
    /// <param name="picturePath">Path of the picture file of the artist, null when it has none.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    public void Show(ArtistMergeColumn column, string? picturePath, Func<string, string> localize)
    {
        ArtistMergeCard card = column.Card;

        Reset(card.Name);

        NameText.Opacity = OpacityFor(column.NameSurvives);
        ShowPicture(picturePath, column.PictureSurvives);

        SetText(CountsText, ArtistMergeTexts.CardCounts(card, localize), true);
        SetText(AlbumsText, card.AlbumNames.Count == 0 ? null : string.Join(", ", card.AlbumNames), true);
        SetText(GenreText, Format(localize(ArtistMergeTextKeys.Genre), card.Style), column.StyleSurvives);
        SetText(CountryText, Format(localize(ArtistMergeTextKeys.Country), card.Country), column.CountrySurvives);
        SetText(FormedYearText, ArtistMergeTexts.FormedYear(card, localize), column.FormedYearSurvives);
        SetText(LifeYearsText, ArtistMergeTexts.LifeYears(card), column.LifeYearsSurvive);
        SetText(BiographyText, string.IsNullOrWhiteSpace(card.Biography) ? null : card.Biography.Trim(), column.BiographySurvives);
        ToolTipService.SetToolTip(BiographyText, string.IsNullOrWhiteSpace(card.Biography) ? null : new TextBlock { Text = card.Biography.Trim(), TextWrapping = TextWrapping.Wrap, MaxWidth = 480 });

        if (!string.IsNullOrWhiteSpace(card.MusicBrainzId))
        {
            string musicBrainzId = card.MusicBrainzId.Trim();

            MusicBrainzLink.Content = musicBrainzId;
            MusicBrainzLink.NavigateUri = new Uri($"https://musicbrainz.org/artist/{Uri.EscapeDataString(musicBrainzId)}");
            MusicBrainzLink.Opacity = OpacityFor(column.MusicBrainzIdSurvives);
            MusicBrainzLink.Visibility = Visibility.Visible;
        }

        if (!card.IsEnriched)
        {
            NotEnrichedText.Text = localize(ArtistMergeTextKeys.NotEnriched);
            NotEnrichedText.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Shows the official name of the artist, or hides its row when it is unknown.</summary>
    /// <param name="name">Name of the artist in the library.</param>
    /// <param name="officialName">The official name, null when unknown.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    public void ShowOfficialName(string name, string? officialName, Func<string, string> localize)
    {
        if (string.IsNullOrWhiteSpace(officialName))
        {
            OfficialNamePanel.Visibility = Visibility.Collapsed;
            return;
        }

        bool differs = ArtistMergeComparison.OfficialNameDiffers(name, officialName);

        OfficialNameText.Text = ArtistMergeTexts.OfficialName(officialName.Trim(), localize);
        OfficialNameWarning.Visibility = differs ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(OfficialNameWarning, differs ? localize(ArtistMergeTextKeys.OfficialNameDiffers) : null);
        OfficialNamePanel.Visibility = Visibility.Visible;
    }

    /// <summary>Shows or hides the badge that tells the biographies write the name of this artist.</summary>
    /// <param name="isNamed">Whether the biographies write this name, and not the name of the other artist.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    public void ShowBiographyName(bool isNamed, Func<string, string> localize)
    {
        BiographyNameText.Text = isNamed ? localize(ArtistMergeTextKeys.NamedInBiography) : string.Empty;
        ToolTipService.SetToolTip(BiographyNameBadge, isNamed ? localize(ArtistMergeTextKeys.NamedInBiographyHelp) : null);
        BiographyNameBadge.Visibility = isNamed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowPicture(string? picturePath, bool survives)
    {
        PictureFrame.Opacity = OpacityFor(survives);

        if (picturePath is null)
            return;

        PictureImage.Source = new BitmapImage(new Uri(picturePath, UriKind.Absolute)) { DecodePixelWidth = 192 };
        PictureImage.Visibility = Visibility.Visible;
        PicturePlaceholder.Visibility = Visibility.Collapsed;
    }

    private static string? Format(string format, string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : string.Format(CultureInfo.CurrentCulture, format, value.Trim());
    }

    private static void SetText(TextBlock block, string? text, bool survives)
    {
        block.Text = text ?? string.Empty;
        block.Opacity = OpacityFor(survives);
        block.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static double OpacityFor(bool survives) => survives ? 1 : LostOpacity;
}