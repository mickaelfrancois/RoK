using System.Collections.Specialized;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Rok.ViewModels.Options;

/// <summary>
/// Drives the library section of the options: music folders, import switches, the "New" badge thresholds and the
/// writing of the tags. It holds no UI type, so it can be created and tested without a window.
/// </summary>
public partial class LibrarySettingsViewModel : ObservableObject
{
    public const int MinRecentDays = 1;

    private readonly IAppOptions _options;
    private readonly ILibraryFolderAccess _folderAccess;
    private readonly IOptionsPrompts _prompts;
    private readonly ILogger<LibrarySettingsViewModel> _logger;

    public LibrarySettingsViewModel(
        IAppOptions options,
        ILibraryFolderAccess folderAccess,
        IOptionsPrompts prompts,
        ILogger<LibrarySettingsViewModel> logger)
    {
        _options = Guard.NotNull(options);
        _folderAccess = Guard.NotNull(folderAccess);
        _prompts = Guard.NotNull(prompts);
        _logger = Guard.NotNull(logger);

        Folders.CollectionChanged += OnFoldersChanged;
    }

    /// <summary>Gets the folders shown in the list: one row per access token that still resolves.</summary>
    public ObservableCollection<LibraryFolderInfo> Folders { get; } = [];

    /// <summary>Gets a value indicating whether a folder can be removed: the last displayed folder never can.</summary>
    public bool CanRemoveFolders => Folders.Count > 1;

    [ObservableProperty]
    public partial bool ShowDuplicateFolderWarning { get; set; }

    public bool RefreshLibraryAtStartup
    {
        get => _options.RefreshLibraryAtStartup;
        set
        {
            if (_options.RefreshLibraryAtStartup == value)
                return;

            _options.RefreshLibraryAtStartup = value;
            OnPropertyChanged();
        }
    }

    public bool HideArtistsWithoutAlbum
    {
        get => _options.HideArtistsWithoutAlbum;
        set
        {
            if (_options.HideArtistsWithoutAlbum == value)
                return;

            _options.HideArtistsWithoutAlbum = value;
            OnPropertyChanged();
        }
    }

    public bool ImportTrackWithArtistGenre
    {
        get => _options.ImportTrackWithArtistGenre;
        set
        {
            if (_options.ImportTrackWithArtistGenre == value)
                return;

            _options.ImportTrackWithArtistGenre = value;
            OnPropertyChanged();
        }
    }

    public bool WriteTagsEnabled
    {
        get => _options.WriteTagsEnabled;
        set
        {
            if (_options.WriteTagsEnabled == value)
                return;

            _options.WriteTagsEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowWriteTagsWarning));
        }
    }

    /// <summary>Gets a value indicating whether the warning about writing into the files is shown: only while the option is on.</summary>
    public bool ShowWriteTagsWarning => _options.WriteTagsEnabled;

    /// <summary>Gets or sets the number of days an album stays "New"; an empty field keeps the value, a value below 1 becomes 1.</summary>
    public double AlbumRecentDays
    {
        get => _options.AlbumRecentThresholdDays;
        set
        {
            if (!TryNormalizeDays(value, out int days) || _options.AlbumRecentThresholdDays == days)
            {
                OnPropertyChanged();

                return;
            }

            _options.AlbumRecentThresholdDays = days;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets the number of days an artist stays "New"; an empty field keeps the value, a value below 1 becomes 1.</summary>
    public double ArtistRecentDays
    {
        get => _options.ArtistRecentThresholdDays;
        set
        {
            if (!TryNormalizeDays(value, out int days) || _options.ArtistRecentThresholdDays == days)
            {
                OnPropertyChanged();

                return;
            }

            _options.ArtistRecentThresholdDays = days;
            OnPropertyChanged();
        }
    }

    /// <summary>Reloads the folder list from the access tokens kept in the options.</summary>
    /// <returns>A task completing when every token was resolved.</returns>
    public async Task LoadAsync()
    {
        Folders.Clear();

        foreach (string token in _options.LibraryTokens ?? [])
        {
            LibraryFolderInfo? folder = await _folderAccess.ResolveAsync(token);

            if (folder is not null)
                Folders.Add(folder);
        }
    }

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        ShowDuplicateFolderWarning = false;

        LibraryFolderInfo? folder;

        try
        {
            folder = await _folderAccess.PickAsync(AcceptPickedPath);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to add a library folder");

            return;
        }

        if (folder is null)
            return;

        _options.LibraryTokens ??= [];
        _options.LibraryTokens.Add(folder.Token);
        Folders.Add(folder);
    }

    [RelayCommand]
    private async Task RemoveFolderAsync(LibraryFolderInfo? folder)
    {
        if (folder is null || !CanRemoveFolders || !Folders.Contains(folder))
            return;

        if (!await _prompts.ConfirmRemoveFolderAsync(folder.Label))
            return;

        _options.LibraryTokens?.RemoveAll(token => string.Equals(token, folder.Token, StringComparison.OrdinalIgnoreCase));
        Folders.Remove(folder);
        ShowDuplicateFolderWarning = false;
        _folderAccess.Revoke(folder.Token);
    }

    private bool AcceptPickedPath(string path)
    {
        bool isDuplicate = IsAlreadyInLibrary(path);
        ShowDuplicateFolderWarning = isDuplicate;

        return !isDuplicate;
    }

    private bool IsAlreadyInLibrary(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string candidate = Path.TrimEndingDirectorySeparator(path);

        return Folders.Any(folder =>
            !string.IsNullOrWhiteSpace(folder.Path)
            && string.Equals(Path.TrimEndingDirectorySeparator(folder.Path), candidate, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryNormalizeDays(double value, out int days)
    {
        days = MinRecentDays;

        if (double.IsNaN(value))
            return false;

        days = (int)Math.Clamp(Math.Round(value), MinRecentDays, int.MaxValue);

        return true;
    }

    private void OnFoldersChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => OnPropertyChanged(nameof(CanRemoveFolders));
}