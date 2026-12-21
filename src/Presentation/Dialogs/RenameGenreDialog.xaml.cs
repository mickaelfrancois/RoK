using Microsoft.UI.Xaml.Controls;

namespace Rok.Dialogs;

/// <summary>Dialog that asks for the new name of a genre.</summary>
public sealed partial class RenameGenreDialog : ContentDialog
{
    private readonly Func<string, string?> _collisionHint;

    /// <summary>Creates the dialog with the current name in the field.</summary>
    /// <param name="currentName">The name the genre has now.</param>
    /// <param name="collisionHint">Gives, while the name is typed, a hint when another genre already carries it, or <see langword="null"/>.</param>
    public RenameGenreDialog(string currentName, Func<string, string?> collisionHint)
    {
        _collisionHint = collisionHint;

        this.InitializeComponent();

        NameBox.Text = currentName;
        NameBox.SelectAll();
    }

    /// <summary>Gets the name typed by the user.</summary>
    public string NameText => NameBox.Text;

    /// <summary>Switches the dialog between waiting and checking the typed name.</summary>
    /// <param name="isBusy">Whether the typed name is being checked.</param>
    public void SetBusy(bool isBusy)
    {
        IsPrimaryButtonEnabled = !isBusy;
        NameBox.IsEnabled = !isBusy;
    }

    /// <summary>Shows why the typed name is refused.</summary>
    /// <param name="message">The translated message.</param>
    public void ShowError(string message)
    {
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ErrorBar.IsOpen = false;

        string? hint = _collisionHint(NameBox.Text);

        HintText.Text = hint ?? string.Empty;
        HintText.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;
    }
}