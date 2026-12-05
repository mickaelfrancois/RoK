using System.Globalization;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;

namespace Rok.Dialogs;

/// <summary>Dialog that merges an artist into another one: the choice, the preview, the progress and the result.</summary>
public sealed partial class MergeArtistDialog : ContentDialog
{
    private readonly ResourceLoader _resourceLoader;
    private readonly ArtistMergeDialogActions _actions;
    private readonly ArtistMergeChoice _first;
    private readonly Dictionary<string, Task<string?>> _officialNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(long, long)> _biographyChoiceDone = [];

    private ArtistMergeChoice? _second;
    private bool _keepFirst;
    private bool _keepBiographyName;
    private bool _isRunning;
    private bool _isLocked;
    private bool _isUpdatingChoice;
    private int _previewVersion;

    /// <summary>Creates the dialog in its choice state.</summary>
    /// <param name="request">What the dialog starts with.</param>
    /// <param name="actions">What the dialog calls to preview, run and search.</param>
    /// <param name="resourceLoader">Gives the texts.</param>
    public MergeArtistDialog(ArtistMergeDialogRequest request, ArtistMergeDialogActions actions, ResourceLoader resourceLoader)
    {
        _resourceLoader = resourceLoader;
        _actions = actions;
        _first = request.First;
        _second = request.Second;
        _keepFirst = request.KeepFirst;
        _keepBiographyName = request.KeepBiographyName;

        this.InitializeComponent();

        Closing += OnClosing;
        Opened += OnOpened;

        PrimaryButtonText = Localize(ArtistMergeTextKeys.StartButton);
        CloseButtonText = Localize(ArtistMergeTextKeys.CancelButton);
        IsPrimaryButtonEnabled = false;

        if (!string.IsNullOrEmpty(request.Intro))
        {
            IntroText.Text = request.Intro;
            IntroText.Visibility = Visibility.Visible;
        }

        if (_second is null)
        {
            OtherBox.PlaceholderText = Localize(ArtistMergeTextKeys.OtherPlaceholder);
            OtherBox.Visibility = Visibility.Visible;
        }

        KeepFirstButton.Content = Localize(ArtistMergeTextKeys.KeepThis);
        KeepSecondButton.Content = Localize(ArtistMergeTextKeys.KeepThis);
        ShowKeepChoice();
    }

    private ArtistMergeChoice? Target => _keepFirst ? _first : _second;

    private ArtistMergeChoice? Source => _keepFirst ? _second : _first;

    /// <summary>Switches between the waiting state and the running state.</summary>
    /// <param name="isRunning">Whether the merge is running.</param>
    public void SetRunning(bool isRunning)
    {
        _isRunning = isRunning;

        ProgressPanel.Visibility = isRunning ? Visibility.Visible : Visibility.Collapsed;
        IsPrimaryButtonEnabled = !isRunning;
        OtherBox.IsEnabled = !isRunning && !_isLocked;
        SetKeepEnabled(!isRunning && !_isLocked);

        if (!isRunning)
            return;

        ErrorBar.IsOpen = false;
        MergeProgress.IsIndeterminate = true;
        ProgressText.Text = string.Empty;
    }

    /// <summary>Shows how many files are written.</summary>
    /// <param name="progress">The progress of the merge.</param>
    public void ReportProgress(ArtistRenameProgress progress)
    {
        MergeProgress.IsIndeterminate = false;
        MergeProgress.Maximum = Math.Max(progress.Total, 1);
        MergeProgress.Value = progress.Done;
        ProgressText.Text = string.Create(CultureInfo.CurrentCulture, $"{progress.Done} / {progress.Total}");
    }

    /// <summary>Shows the result of a merge that did not complete and lets the user try again.</summary>
    /// <param name="attempt">The attempt.</param>
    public void ShowAttempt(ArtistMergeAttempt attempt)
    {
        CloseButtonText = Localize(ArtistMergeTextKeys.CloseButton);
        IsPrimaryButtonEnabled = true;

        if (attempt.Outcome is null)
        {
            ShowError(attempt.Error ?? Localize(ArtistMergeTextKeys.GenericError));
            return;
        }

        switch (attempt.Outcome.State)
        {
            case EArtistRenameState.Partial:
                LockChoice();
                PrimaryButtonText = Localize(ArtistMergeTextKeys.ResumeButton);
                ShowSection(ArtistMergeTextKeys.FailuresHeader, ArtistRenameTexts.FailureLines(attempt.Outcome.Failures, Localize), clear: true);
                break;

            case EArtistRenameState.Blocked:
                ShowSection(ArtistMergeTextKeys.BlockersHeader, ArtistRenameTexts.BlockerLines(attempt.Outcome.Blockers, Localize), clear: true);
                break;

            default:
                ShowError(Localize(ArtistMergeTextKeys.GenericError));
                break;
        }
    }

    /// <summary>Gives the artists the next merge uses.</summary>
    /// <returns>The merged artist and the kept artist, null when the user has not chosen the other artist yet.</returns>
    public (long SourceId, long TargetId)? CurrentPair()
    {
        ArtistMergeChoice? source = Source;
        ArtistMergeChoice? target = Target;

        return source is null || target is null ? null : (source.Id, target.Id);
    }

    private void LockChoice()
    {
        _isLocked = true;
        OtherBox.IsEnabled = false;
        SetKeepEnabled(false);
    }

    private void SetKeepEnabled(bool isEnabled)
    {
        KeepFirstButton.IsEnabled = isEnabled;
        KeepSecondButton.IsEnabled = isEnabled;
    }

    private void ShowKeepChoice()
    {
        if (_second is null)
        {
            ColumnsGrid.Visibility = Visibility.Collapsed;
            return;
        }

        _isUpdatingChoice = true;

        KeepFirstButton.IsChecked = _keepFirst;
        KeepSecondButton.IsChecked = !_keepFirst;
        ColumnsGrid.Visibility = Visibility.Visible;
        ResetColumns();

        _isUpdatingChoice = false;
    }

    private async void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        if (_second is not null)
            await RefreshPreviewAsync();
    }

    private async void OtherBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        if (_second is not null)
        {
            _second = null;
            ShowKeepChoice();
            await RefreshPreviewAsync();
        }

        IReadOnlyList<ArtistMergeChoice> choices = sender.Text.Trim().Length == 0
            ? []
            : await _actions.SearchAsync(sender.Text);

        sender.ItemsSource = choices;
    }

    private async void OtherBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is not ArtistMergeChoice choice)
            return;

        _second = choice;
        ShowKeepChoice();
        await RefreshPreviewAsync();
    }

    private async void KeepButton_Checked(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingChoice || _second is null)
            return;

        bool keepFirst = ReferenceEquals(sender, KeepFirstButton);

        if (keepFirst == _keepFirst)
            return;

        _keepFirst = keepFirst;
        await RefreshPreviewAsync();
    }

    private async Task RefreshPreviewAsync()
    {
        (long SourceId, long TargetId)? pair = CurrentPair();

        IsPrimaryButtonEnabled = false;
        ErrorBar.IsOpen = false;
        ClearDetails();

        int version = ++_previewVersion;

        if (pair is null)
            return;

        ArtistMergePreviewAttempt attempt = await _actions.PreviewAsync(pair.Value.SourceId, pair.Value.TargetId);

        if (version != _previewVersion)
            return;

        if (attempt.Preview is null)
        {
            ShowError(attempt.Error ?? Localize(ArtistMergeTextKeys.GenericError));
            return;
        }

        if (TryKeepBiographyName(attempt.Preview))
        {
            await RefreshPreviewAsync();
            return;
        }

        ShowPreview(attempt.Preview);
        IsPrimaryButtonEnabled = attempt.Preview.Blockers.Count == 0;

        await ShowOfficialNamesAsync(attempt.Preview, version);
    }

    private bool TryKeepBiographyName(ArtistMergePreview preview)
    {
        (long, long) pair = (Math.Min(preview.SourceId, preview.TargetId), Math.Max(preview.SourceId, preview.TargetId));

        if (!_keepBiographyName || _isLocked || !_biographyChoiceDone.Add(pair))
            return false;

        bool? keepFirst = ArtistMergeComparison.KeepFirstFromBiography(preview, _first.Id);

        if (keepFirst is null)
            return false;

        _keepFirst = keepFirst.Value;
        ShowKeepChoice();

        return true;
    }

    private void ShowPreview(ArtistMergePreview preview)
    {
        SummaryText.Text = ArtistMergeTexts.Summary(preview, Localize);
        CountsText.Text = ArtistMergeTexts.Counts(preview, Localize);
        ShowUpdatedAlbums(preview.UpdatedAlbums);

        ShowSection(ArtistMergeTextKeys.BlockersHeader, ArtistRenameTexts.BlockerLines(preview.Blockers, Localize), clear: true);
        ShowSection(ArtistMergeTextKeys.PlaylistsHeader, ArtistMergeTexts.PlaylistLines(preview, Localize), clear: false);

        ShowEvidence(preview.Evidence);
        ShowColumns(preview);
    }

    private void ShowUpdatedAlbums(IReadOnlyList<ArtistMergeUpdatedAlbum> albums)
    {
        ChangesHeaderText.Text = Localize(ArtistMergeTextKeys.ChangesHeader);
        UpdatedAlbumsPanel.Children.Clear();

        foreach (ArtistMergeUpdatedAlbum album in albums)
            UpdatedAlbumsPanel.Children.Add(UpdatedAlbumRow(album));

        ChangesBorder.Visibility = Visibility.Visible;
    }

    private Grid UpdatedAlbumRow(ArtistMergeUpdatedAlbum album)
    {
        Grid row = new() { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        FontIcon icon = new() { Glyph = "", FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        TextBlock name = new()
        {
            Text = ArtistMergeTexts.UpdatedAlbumName(album, Localize),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            FontStyle = album.Name is null ? Windows.UI.Text.FontStyle.Italic : Windows.UI.Text.FontStyle.Normal
        };
        TextBlock tracks = new()
        {
            Text = ArtistMergeTexts.UpdatedAlbumTracks(album, Localize),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextFillColorSecondaryBrush"]
        };

        Grid.SetColumn(name, 1);
        Grid.SetColumn(tracks, 3);
        row.Children.Add(icon);
        row.Children.Add(name);
        row.Children.Add(tracks);

        if (album.JoinsExistingAlbum)
        {
            Border badge = new()
            {
                Padding = new Thickness(6, 1, 6, 1),
                CornerRadius = new CornerRadius(4),
                VerticalAlignment = VerticalAlignment.Center,
                Background = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["AccentFillColorDefaultBrush"],
                Child = new TextBlock
                {
                    Text = Localize(ArtistMergeTextKeys.JoinsAlbum),
                    Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["CaptionTextBlockStyle"],
                    Foreground = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextOnAccentFillColorPrimaryBrush"]
                }
            };

            Grid.SetColumn(badge, 2);
            row.Children.Add(badge);
        }

        return row;
    }

    private void ShowEvidence(ArtistMergeEvidence evidence)
    {
        string? message = ArtistMergeTexts.Evidence(evidence, Localize);

        if (message is null)
        {
            EvidenceBar.IsOpen = false;
            return;
        }

        EvidenceBar.Severity = evidence.Likeness == EArtistMergeLikeness.Probable ? InfoBarSeverity.Success : InfoBarSeverity.Informational;
        EvidenceBar.Message = message;
        EvidenceBar.IsOpen = true;
    }

    private void ShowColumns(ArtistMergePreview preview)
    {
        ArtistMergeCard firstCard = preview.SourceCard.Id == _first.Id ? preview.SourceCard : preview.TargetCard;
        ArtistMergeCard secondCard = preview.SourceCard.Id == _first.Id ? preview.TargetCard : preview.SourceCard;
        string? firstPicture = _actions.PicturePath(firstCard.Name);
        string? secondPicture = _actions.PicturePath(secondCard.Name);

        (ArtistMergeColumn first, ArtistMergeColumn second) = ArtistMergeComparison.Columns(preview, _first.Id, firstPicture is not null, secondPicture is not null);

        long? namedId = preview.BiographyNamedArtistId;

        FirstCard.Show(first, firstPicture, Localize);
        SecondCard.Show(second, secondPicture, Localize);
        FirstCard.ShowBiographyName(namedId == firstCard.Id, Localize);
        SecondCard.ShowBiographyName(namedId == secondCard.Id, Localize);
        HighlightKept(first.IsKept);
    }

    private async Task ShowOfficialNamesAsync(ArtistMergePreview preview, int version)
    {
        List<(ArtistMergeCard Card, Task<string?> OfficialName)> requests = [];

        foreach (ArtistMergeCard card in new[] { preview.SourceCard, preview.TargetCard })
        {
            if (string.IsNullOrWhiteSpace(card.MusicBrainzId))
                continue;

            string musicBrainzId = card.MusicBrainzId.Trim();

            if (!_officialNames.TryGetValue(musicBrainzId, out Task<string?>? officialName))
            {
                officialName = _actions.OfficialNameAsync(musicBrainzId);
                _officialNames[musicBrainzId] = officialName;
            }

            requests.Add((card, officialName));
        }

        foreach ((ArtistMergeCard card, Task<string?> officialName) in requests)
        {
            string? name = await officialName;

            if (version != _previewVersion)
                return;

            ArtistMergeCardView view = card.Id == _first.Id ? FirstCard : SecondCard;
            view.ShowOfficialName(card.Name, name, Localize);
        }
    }

    private void HighlightKept(bool isFirstKept)
    {
        Style column = (Style)Resources["MergeColumnStyle"];
        Style kept = (Style)Resources["KeptMergeColumnStyle"];

        FirstColumnBorder.Style = isFirstKept ? kept : column;
        SecondColumnBorder.Style = isFirstKept ? column : kept;
    }

    private void ResetColumns()
    {
        string keepThis = Localize(ArtistMergeTextKeys.KeepThis);

        FirstCard.Reset(_first.Name);
        SecondCard.Reset(_second?.Name ?? string.Empty);
        AutomationProperties.SetName(KeepFirstButton, $"{keepThis} {_first.Name}");
        AutomationProperties.SetName(KeepSecondButton, $"{keepThis} {_second?.Name}");
        HighlightKept(_keepFirst);
    }

    private void ClearDetails()
    {
        SummaryText.Text = string.Empty;
        CountsText.Text = string.Empty;
        UpdatedAlbumsPanel.Children.Clear();
        ChangesBorder.Visibility = Visibility.Collapsed;
        DetailPanel.Children.Clear();
        DetailScroll.Visibility = Visibility.Collapsed;
        EvidenceBar.IsOpen = false;

        if (_second is not null)
            ResetColumns();
    }

    private void ShowSection(string headerKey, IReadOnlyList<string> lines, bool clear)
    {
        if (clear)
            DetailPanel.Children.Clear();

        if (lines.Count > 0)
        {
            AddLine(Localize(headerKey), isHeader: true);

            foreach (string line in lines)
                AddLine(line, isHeader: false);
        }

        DetailScroll.Visibility = DetailPanel.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AddLine(string text, bool isHeader)
    {
        TextBlock block = new()
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Margin = new Thickness(0, isHeader ? 8 : 0, 0, 2)
        };

        if (isHeader)
            block.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["BodyStrongTextBlockStyle"];

        DetailPanel.Children.Add(block);
        DetailScroll.Visibility = Visibility.Visible;
    }

    private void ShowError(string message)
    {
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
    {
        if (_isRunning)
            args.Cancel = true;
    }

    private string Localize(string key) => _resourceLoader.GetString(key);
}