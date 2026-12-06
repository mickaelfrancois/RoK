using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.LibraryHealth;

namespace Rok.Dialogs;

/// <summary>Dialog that shows what replacing an album by a rip does, and lets the user settle the rows to check.</summary>
public sealed partial class ReplaceAlbumDialog : ContentDialog
{
    /// <summary>Creates the dialog.</summary>
    /// <param name="viewModel">The loaded view model the dialog shows.</param>
    public ReplaceAlbumDialog(ReplaceAlbumDialogViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    /// <summary>Gets the view model the dialog shows.</summary>
    public ReplaceAlbumDialogViewModel ViewModel { get; }
}