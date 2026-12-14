using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rok.ViewModels.Options;

namespace Rok.Pages.OptionsSections;

/// <summary>The Library section of the options page.</summary>
public sealed partial class LibrarySection : UserControl
{
    private readonly IStringResourceProvider _resources;
    private readonly List<SettingsCard> _folderCards = [];
    private LibrarySettingsViewModel? _subscribedTo;

    /// <summary>Creates the section.</summary>
    public LibrarySection()
    {
        _resources = App.ServiceProvider.GetRequiredService<IStringResourceProvider>();

        InitializeComponent();

        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Unsubscribe();
    }

    /// <summary>Gets or sets the view model shown. Set it right after the section is created.</summary>
    public LibrarySettingsViewModel? ViewModel
    {
        get;
        set
        {
            Unsubscribe();
            field = value;
            Bindings.Update();
            Subscribe();
        }
    }

    /// <summary>Scrolls the file writing setting into view.</summary>
    public void BringTagWritingIntoView()
    {
        WriteTagsCard.StartBringIntoView();
    }

    private void Subscribe()
    {
        if (ViewModel is null || _subscribedTo is not null)
            return;

        _subscribedTo = ViewModel;
        _subscribedTo.Folders.CollectionChanged += OnFoldersChanged;
        _subscribedTo.PropertyChanged += OnViewModelPropertyChanged;
        RebuildFolderRows();
    }

    private void Unsubscribe()
    {
        if (_subscribedTo is null)
            return;

        _subscribedTo.Folders.CollectionChanged -= OnFoldersChanged;
        _subscribedTo.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribedTo = null;
    }

    private void OnFoldersChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildFolderRows();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LibrarySettingsViewModel.CanRemoveFolders))
            RebuildFolderRows();
    }

    private void RebuildFolderRows()
    {
        if (ViewModel is not { } viewModel)
            return;

        foreach (SettingsCard card in _folderCards)
            FoldersExpander.Items.Remove(card);

        _folderCards.Clear();

        bool canRemove = viewModel.CanRemoveFolders;
        string removeText = _resources.GetString("OptionsPageLibraryRemoveFolder");
        string removeTip = _resources.GetString(canRemove ? "OptionsPageLibraryRemoveFolderTip" : "OptionsPageLibraryRemoveLastFolderTip");

        foreach (LibraryFolderInfo folder in viewModel.Folders)
        {
            Button removeButton = new()
            {
                Content = removeText,
                Command = viewModel.RemoveFolderCommand,
                CommandParameter = folder,
                IsEnabled = canRemove
            };

            ToolTipService.SetToolTip(removeButton, removeTip);

            SettingsCard card = new()
            {
                Header = folder.Label,
                HeaderIcon = new FontIcon { Glyph = "" },
                Content = removeButton
            };

            _folderCards.Add(card);
            FoldersExpander.Items.Add(card);
        }

        FoldersExpander.Description = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            _resources.GetString(viewModel.Folders.Count == 1 ? "OptionsPageLibraryFoldersCountOne" : "OptionsPageLibraryFoldersCountOther"),
            viewModel.Folders.Count);
    }
}