using System.Globalization;
using Microsoft.UI.Xaml.Controls;

namespace Rok.Dialogs;

public sealed partial class EditArtistDialog : ContentDialog
{
    /// <summary>Gets or sets the typed name.</summary>
    public string NameText { get; set; } = string.Empty;

    /// <summary>Gets or sets how the name field behaves. It must be set before the dialog is shown.</summary>
    public ArtistNameMode NameMode { get; set; } = ArtistNameMode.Hidden;

    public Visibility NameVisibility => NameMode == ArtistNameMode.Hidden ? Visibility.Collapsed : Visibility.Visible;

    public bool IsNameEnabled => NameMode == ArtistNameMode.Editable;

    public string? MusicBrainzID { get; set; }

    public string? FormedYear { get; set; }

    public string? BornYear { get; set; }

    public string? DiedYear { get; set; }

    public bool Disbanded { get; set; }

    public bool IsLock { get; set; }

    public string? Members { get; set; }

    public string? Biography { get; set; }

    public string? WikipediaUrl { get; set; }

    public string? OfficialSiteUrl { get; set; }

    public string? FacebookUrl { get; set; }

    public string? TwitterUrl { get; set; }

    public string? FlickrUrl { get; set; }

    public string? InstagramUrl { get; set; }

    public string? TiktokUrl { get; set; }

    public string? ThreadsUrl { get; set; }

    public string? SongkickUrl { get; set; }

    public string? SoundcloudUrl { get; set; }

    public string? ImdbUrl { get; set; }

    public string? LastFmUrl { get; set; }

    public string? DiscogsUrl { get; set; }

    public string? BandsintownUrl { get; set; }

    public string? YoutubeUrl { get; set; }

    public string? AllMusicUrl { get; set; }

    public string? AudioDbID { get; set; }

    /// <summary>Gets or sets the chosen country; null when none.</summary>
    public long? CountryId { get; set; }

    /// <summary>Gets or sets the countries the user can pick.</summary>
    public IReadOnlyList<CountryDto> Countries { get; set; } = [];

    /// <summary>Gets or sets the typed genre.</summary>
    public string? GenreName { get; set; }

    /// <summary>Gets or sets a value indicating whether the genre can be edited.</summary>
    public bool GenreEditable { get; set; }

    public Visibility GenreLockedVisibility => GenreEditable ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Gets or sets the names of the genres the genre field suggests.</summary>
    public IReadOnlyList<string> GenreSuggestions { get; set; } = [];

    /// <summary>Gets or sets the typed tags, separated by commas.</summary>
    public string? Tags { get; set; }

    /// <summary>Gets or sets what warns that another artist already carries the typed name; null when there is none.</summary>
    public Func<string, string?>? DuplicateHint { get; set; }

    public EditArtistDialog()
    {
        this.InitializeComponent();
        Opened += (_, _) => FillCountries();
    }

    /// <summary>Copies the values the artist has now into the dialog.</summary>
    /// <param name="values">The current values.</param>
    public void Load(ArtistEditValues values)
    {
        NameText = values.Name ?? string.Empty;
        MusicBrainzID = values.MusicBrainzID;
        FormedYear = values.FormedYear;
        BornYear = values.BornYear;
        DiedYear = values.DiedYear;
        Disbanded = values.Disbanded;
        IsLock = values.IsLock;
        Members = values.Members;
        Biography = values.Biography;
        WikipediaUrl = values.WikipediaUrl;
        OfficialSiteUrl = values.OfficialSiteUrl;
        FacebookUrl = values.FacebookUrl;
        TwitterUrl = values.TwitterUrl;
        FlickrUrl = values.FlickrUrl;
        InstagramUrl = values.InstagramUrl;
        TiktokUrl = values.TiktokUrl;
        ThreadsUrl = values.ThreadsUrl;
        SongkickUrl = values.SongkickUrl;
        SoundcloudUrl = values.SoundcloudUrl;
        ImdbUrl = values.ImdbUrl;
        LastFmUrl = values.LastFmUrl;
        DiscogsUrl = values.DiscogsUrl;
        BandsintownUrl = values.BandsintownUrl;
        YoutubeUrl = values.YoutubeUrl;
        AllMusicUrl = values.AllMusicUrl;
        AudioDbID = values.AudioDbID;
        CountryId = values.CountryId;
        GenreName = values.GenreName;
        GenreEditable = values.GenreEditable;
        Tags = values.Tags;
    }

    /// <summary>Reads the values typed in the dialog.</summary>
    /// <returns>The values.</returns>
    public ArtistEditValues ReadValues()
    {
        return new ArtistEditValues
        {
            Name = NameText,
            MusicBrainzID = MusicBrainzID,
            FormedYear = FormedYear,
            BornYear = BornYear,
            DiedYear = DiedYear,
            Disbanded = Disbanded,
            IsLock = IsLock,
            Members = Members,
            Biography = Biography,
            WikipediaUrl = WikipediaUrl,
            OfficialSiteUrl = OfficialSiteUrl,
            FacebookUrl = FacebookUrl,
            TwitterUrl = TwitterUrl,
            FlickrUrl = FlickrUrl,
            InstagramUrl = InstagramUrl,
            TiktokUrl = TiktokUrl,
            ThreadsUrl = ThreadsUrl,
            SongkickUrl = SongkickUrl,
            SoundcloudUrl = SoundcloudUrl,
            ImdbUrl = ImdbUrl,
            LastFmUrl = LastFmUrl,
            DiscogsUrl = DiscogsUrl,
            BandsintownUrl = BandsintownUrl,
            YoutubeUrl = YoutubeUrl,
            AllMusicUrl = AllMusicUrl,
            AudioDbID = AudioDbID,
            CountryId = CountryId,
            GenreName = GenreName,
            GenreEditable = GenreEditable,
            Tags = Tags
        };
    }

    /// <summary>Shows the reason the typed values are refused, under the faulty field.</summary>
    /// <param name="error">The faulty field and its message.</param>
    public void ShowFieldError(ArtistEditError error)
    {
        if (error.IsName && NameMode != ArtistNameMode.Hidden)
        {
            ShowNameError(error.Message);

            return;
        }

        FieldErrorBar.Message = error.Message;
        FieldErrorBar.IsOpen = true;

        if (error.Field == ArtistEditError.GenreField)
        {
            GenreInput.Focus(FocusState.Programmatic);

            return;
        }

        LinksExpander.IsExpanded = true;

        if (FindName($"{error.Field}Input") is TextBox faulty)
            faulty.Focus(FocusState.Programmatic);
    }

    /// <summary>Shows the reason the name is refused under the name field.</summary>
    /// <param name="message">The translated message.</param>
    public void ShowNameError(string message)
    {
        NameInput.Description = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"]
        };
    }

    /// <summary>Disables the save button while the values are being checked.</summary>
    /// <param name="isBusy">Whether the check is running.</param>
    public void SetBusy(bool isBusy)
    {
        IsPrimaryButtonEnabled = !isBusy;

        if (isBusy)
            FieldErrorBar.IsOpen = false;
    }

    private void YearInput_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        args.Cancel = !args.NewText.All(char.IsAsciiDigit);
    }

    private void NameInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        string? hint = NameMode == ArtistNameMode.Editable ? DuplicateHint?.Invoke(NameInput.Text) : null;

        NameInput.Description = hint is null
            ? null
            : new TextBlock
            {
                Text = hint,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCautionBrush"]
            };
    }

    private void GenreInput_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        string typed = sender.Text.Trim();

        sender.ItemsSource = typed.Length == 0
            ? null
            : GenreSuggestions
                .Where(name => name.Contains(typed, StringComparison.CurrentCultureIgnoreCase))
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                .Take(8)
                .ToList();
    }

    private void CountryInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = CountryInput.SelectedIndex;

        if (index < 0)
            return;

        CountryId = index == 0 ? null : Countries[index - 1].Id;
    }

    private void FillCountries()
    {
        bool french = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";

        foreach (CountryDto country in Countries)
            CountryInput.Items.Add(french && country.French.Length > 0 ? country.French : country.English);

        long? chosen = CountryId;
        int selected = chosen is null ? -1 : Countries.ToList().FindIndex(country => country.Id == chosen);

        CountryInput.SelectedIndex = chosen is not null && selected < 0 ? -1 : selected + 1;
    }
}