using Microsoft.UI.Xaml.Controls;

namespace Rok.Dialogs;

/// <summary>Dialog that asks which genre the displayed genre is merged into.</summary>
public sealed partial class MergeGenreDialog : ContentDialog
{
    /// <summary>Creates the dialog with the genres the user can pick.</summary>
    /// <param name="candidates">The genres the displayed genre can be merged into.</param>
    public MergeGenreDialog(IReadOnlyList<GenreMergeChoice> candidates)
    {
        this.InitializeComponent();

        TargetBox.ItemsSource = candidates;
    }

    /// <summary>Gets the genre picked by the user, or <see langword="null"/> when none is picked yet.</summary>
    public GenreMergeChoice? Selected => TargetBox.SelectedItem as GenreMergeChoice;

    private void TargetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        IsPrimaryButtonEnabled = Selected is not null;
    }
}