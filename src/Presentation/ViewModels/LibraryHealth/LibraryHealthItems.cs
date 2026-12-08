using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.LibraryHealth.Deletion;
using AsyncRelayCommand = CommunityToolkit.Mvvm.Input.AsyncRelayCommand;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>The six lists of the library health screen, in the order of their cards.</summary>
public enum ELibraryHealthSection
{
    Duplicates,
    Quality,
    Covers,
    Tags,
    Artists,
    Consistency
}

/// <summary>The four lists of the consistency section.</summary>
public enum EConsistencyFilter
{
    Folders,
    TrackCounts,
    Playlists,
    MissingFiles
}

/// <summary>The two lists of the artists section.</summary>
public enum EArtistFilter
{
    Names,
    Photo
}

/// <summary>A card or a pill the user clicks to choose what the screen lists.</summary>
public sealed partial class HealthChoiceItem : ObservableObject
{
    /// <summary>Creates the choice.</summary>
    /// <param name="select">Runs when the user picks it.</param>
    public HealthChoiceItem(Action select)
    {
        SelectCommand = new RelayCommand(select);
    }

    /// <summary>Gets the command that picks the choice.</summary>
    public IRelayCommand SelectCommand { get; }

    [ObservableProperty]
    public partial string Label { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Count { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Hint { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>One file of a duplicate group.</summary>
public sealed class DuplicateFileItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="file">The file.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    public DuplicateFileItem(DuplicateFile file, LibraryHealthTexts texts, ILibraryHealthActions actions)
    {
        TrackId = file.TrackId;
        Path = file.Path;
        AlbumId = file.AlbumId;
        Album = string.IsNullOrWhiteSpace(file.AlbumName) ? LibraryHealthTexts.Dash : file.AlbumName;
        Format = file.Format;
        IsLossless = file.IsLossless;
        IsBest = file.IsBest;
        Quality = texts.Quality(file);
        Size = texts.Size(file.Size);
        PlayText = texts.Get(LibraryHealthTextKeys.PlayAction);
        OpenAlbumText = texts.Get(LibraryHealthTextKeys.OpenAlbumTip);
        OpenFolderText = texts.Get(LibraryHealthTextKeys.OpenFolderTip);
        PlayCommand = new AsyncRelayCommand(async () => _ = await actions.PlayTrackAsync(file.TrackId));
        OpenAlbumCommand = new RelayCommand(() => actions.OpenAlbum(file.AlbumId!.Value), () => file.AlbumId.HasValue);
        OpenFolderCommand = new AsyncRelayCommand(async () => _ = await actions.RevealFileAsync(file.Path));
    }

    public long TrackId { get; }

    public string Path { get; }

    public long? AlbumId { get; }

    public string Album { get; }

    /// <summary>Gets the format badge, for example "FLAC".</summary>
    public string Format { get; }

    /// <summary>Gets whether the format is lossless, which the badge shows in the success style.</summary>
    public bool IsLossless { get; }

    /// <summary>Gets whether this file is the best quality of its group.</summary>
    public bool IsBest { get; }

    public string Quality { get; }

    public string Size { get; }

    /// <summary>Gets the accessible name of the icon-only play button.</summary>
    public string PlayText { get; }

    /// <summary>Gets the tooltip of the icon-only button that opens the album.</summary>
    public string OpenAlbumText { get; }

    /// <summary>Gets the tooltip of the icon-only button that opens the file folder.</summary>
    public string OpenFolderText { get; }

    public IAsyncRelayCommand PlayCommand { get; }

    public IRelayCommand OpenAlbumCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }
}

/// <summary>An album holding files of poor quality.</summary>
public sealed class LowQualityAlbumItem
{
    private readonly string? _artistName;

    /// <summary>Creates the item.</summary>
    /// <param name="album">The report row.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    /// <param name="onDeleted">Runs the analysis again once the files of the album were deleted or replaced.</param>
    /// <param name="replaceEnabled">Whether the "replace with a rip" action is turned on by the Features section.</param>
    public LowQualityAlbumItem(LowQualityAlbum album, LibraryHealthTexts texts, ILibraryHealthActions actions, Func<Task> onDeleted, bool replaceEnabled = false)
    {
        Kind = album.Kind;
        KindText = texts.Get(album.Kind switch
        {
            EQualityIssueKind.Low => LibraryHealthTextKeys.QualityBadgeLow,
            EQualityIssueKind.Medium => LibraryHealthTextKeys.QualityBadgeMedium,
            _ => LibraryHealthTextKeys.QualityBadgeSuspect
        });
        AlbumId = album.AlbumId;
        _artistName = album.ArtistName;
        Title = string.IsNullOrWhiteSpace(album.AlbumName) ? texts.Get(LibraryHealthTextKeys.NoAlbum) : album.AlbumName;
        Subtitle = texts.QualitySubtitle(album.IsCompilation ? texts.Get(LibraryHealthTextKeys.Compilation) : album.ArtistName, album.AffectedCount, album.TrackCount, album.MinKbps, album.MaxKbps);
        OpenAlbumText = texts.Get(album.AlbumId.HasValue ? LibraryHealthTextKeys.OpenAlbumTip : LibraryHealthTextKeys.OpenArtistTip);
        OpenFolderText = texts.Get(LibraryHealthTextKeys.OpenFolderTip);
        DeleteText = texts.Get(LibraryHealthTextKeys.DeleteAlbumTip);
        ReplaceText = texts.Get(ReplaceAlbumTextKeys.Tip);

        var firstPath = album.Tracks.Count > 0 ? album.Tracks[0].Path : null;
        var canDelete = album.AlbumId.HasValue && album.Tracks.Any(track => !string.IsNullOrWhiteSpace(track.Path));

        OpenAlbumCommand = new RelayCommand(
            () =>
            {
                if (album.AlbumId is { } albumId)
                    actions.OpenAlbum(albumId);
                else if (album.ArtistId is { } artistId)
                    actions.OpenArtist(artistId);
            },
            () => album.AlbumId.HasValue || album.ArtistId.HasValue);
        OpenFolderCommand = new AsyncRelayCommand(
            async () => _ = await actions.RevealFileAsync(firstPath!),
            () => !string.IsNullOrWhiteSpace(firstPath));
        DeleteCommand = new AsyncRelayCommand(
            () => DeleteAlbumAsync(album.AlbumId!.Value, Title, texts, actions, onDeleted),
            () => canDelete);
        IsReplaceVisible = replaceEnabled && canDelete;
        ReplaceCommand = new AsyncRelayCommand(
            () => ReplaceAlbumAsync(album.AlbumId!.Value, Title, texts, actions, onDeleted),
            () => IsReplaceVisible);
    }

    /// <summary>
    /// Asks for the folder of a rip, previews what replacing the album would do, shows the dialog, then tells the result.
    /// The analysis runs again once the import that reads the new files ends.
    /// </summary>
    /// <param name="albumId">The album.</param>
    /// <param name="albumName">The name of the album, shown in the messages.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions.</param>
    /// <param name="reanalyze">Runs the analysis again.</param>
    /// <returns>A task that ends with the flow.</returns>
    public static async Task ReplaceAlbumAsync(long albumId, string albumName, LibraryHealthTexts texts, ILibraryHealthActions actions, Func<Task> reanalyze)
    {
        var replaceTexts = new ReplaceAlbumTexts(texts);
        var folder = await actions.PickRipFolderAsync(actions.LastReplaceAlbumFolder);

        if (string.IsNullOrWhiteSpace(folder))
            return;

        await actions.SaveLastReplaceAlbumFolderAsync(Path.GetDirectoryName(folder) ?? folder);

        var title = replaceTexts.Format(ReplaceAlbumTextKeys.Title, albumName);
        var closeText = replaceTexts.Get(ReplaceAlbumTextKeys.Close);
        var viewModel = new ReplaceAlbumDialogViewModel(actions, replaceTexts);

        if (!await viewModel.LoadAsync(albumId, folder))
        {
            await actions.ShowMessageAsync(title, viewModel.LoadError, closeText);

            return;
        }

        // Subscribed before the dialog: the import starts as soon as the replacement ends. The subscription ends with that
        // import, so it stays alive past this method once the album is replaced.
        var importEnd = actions.WatchLibraryImportEnd(reanalyze);

        try
        {
            await actions.ShowReplaceAlbumDialogAsync(viewModel);
        }
        catch
        {
            importEnd.Dispose();

            throw;
        }

        if (viewModel.Outcome is not { } outcome)
        {
            importEnd.Dispose();

            return;
        }

        await actions.ShowMessageAsync(title, replaceTexts.Done(outcome.Warnings), closeText);
    }

    /// <summary>
    /// Previews what deleting the album sends to the Recycle Bin, asks for a confirmation, deletes, then runs the
    /// analysis again. A refusal or a partial failure is shown in a message.
    /// </summary>
    /// <param name="albumId">The album.</param>
    /// <param name="albumName">The name of the album, shown in the dialogs.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions.</param>
    /// <param name="onDeleted">Runs the analysis again once tracks were removed.</param>
    /// <returns>A task that ends with the flow.</returns>
    public static async Task DeleteAlbumAsync(long albumId, string albumName, LibraryHealthTexts texts, ILibraryHealthActions actions, Func<Task> onDeleted)
    {
        var title = texts.Format(LibraryHealthTextKeys.DeleteAlbumTitle, albumName);
        var closeText = texts.Get(LibraryHealthTextKeys.DeleteAlbumClose);
        var previewResult = await actions.PreviewAlbumDeletionAsync(albumId);

        if (previewResult.Preview is not { } preview || preview.Plan.Targets.Count == 0)
        {
            await actions.ShowMessageAsync(title, texts.DeleteAlbumRefusal(previewResult.ErrorCode), closeText);

            return;
        }

        var confirmed = await actions.ConfirmAsync(
            title,
            texts.DeleteAlbumConfirmation(preview),
            texts.Get(LibraryHealthTextKeys.DeleteAlbumConfirm),
            texts.Get(LibraryHealthTextKeys.CancelButton));

        if (!confirmed)
            return;

        var result = await actions.DeleteAlbumFilesAsync(albumId, preview.Plan.Targets);

        if (result.Outcome is not { } outcome)
        {
            await actions.ShowMessageAsync(title, texts.DeleteAlbumRefusal(result.ErrorCode), closeText);

            return;
        }

        if (outcome.FailedFiles.Count > 0)
            await actions.ShowMessageAsync(title, texts.DeleteAlbumPartial(outcome.FailedFiles), closeText);

        await onDeleted();
    }

    public EQualityIssueKind Kind { get; }

    /// <summary>Gets the short label of the kind, shown as a badge since the list mixes every kind.</summary>
    public string KindText { get; }

    public long? AlbumId { get; }

    /// <summary>Gets the album name, or the "without album" text.</summary>
    public string Title { get; }

    public string Subtitle { get; }

    /// <summary>Tells whether the album name or the artist name contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the row is kept.</returns>
    public bool Matches(string search) => LibraryHealthSearch.Matches(search, Title, _artistName);

    /// <summary>Gets the tooltip of the icon-only button that opens the album.</summary>
    public string OpenAlbumText { get; }

    /// <summary>Gets the tooltip of the icon-only button that opens the folder of the first affected file.</summary>
    public string OpenFolderText { get; }

    public IRelayCommand OpenAlbumCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }

    /// <summary>Gets the tooltip of the icon-only button that deletes the files of the album.</summary>
    public string DeleteText { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    /// <summary>Gets the tooltip of the icon-only button that replaces the album by a rip.</summary>
    public string ReplaceText { get; }

    /// <summary>Gets whether the replace button is shown: the feature is on and the album has an id and files.</summary>
    public bool IsReplaceVisible { get; }

    public IAsyncRelayCommand ReplaceCommand { get; }
}

/// <summary>A duplicate group: tracks with the same artist, title and duration.</summary>
public sealed class DuplicateGroupItem
{
    private readonly string? _artistName;

    /// <summary>Creates the item.</summary>
    /// <param name="group">The group.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the rows.</param>
    public DuplicateGroupItem(DuplicateGroup group, LibraryHealthTexts texts, ILibraryHealthActions actions)
    {
        Title = group.Title;
        _artistName = group.ArtistName;
        ArtistId = group.ArtistId;
        Subtitle = texts.GroupSubtitle(group.ArtistName, group.Files.Count);
        Files = [.. group.Files.Select(file => new DuplicateFileItem(file, texts, actions))];
        OpenArtistCommand = new RelayCommand(() => actions.OpenArtist(group.ArtistId));
    }

    public string Title { get; }

    public string Subtitle { get; }

    public long ArtistId { get; }

    public IReadOnlyList<DuplicateFileItem> Files { get; }

    /// <summary>Tells whether the title, the artist, or an album or path of its files contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the group is kept.</returns>
    public bool Matches(string search)
    {
        return LibraryHealthSearch.Matches(search, Title, _artistName)
            || Files.Any(file => LibraryHealthSearch.Matches(search, file.Album, file.Path));
    }

    public IRelayCommand OpenArtistCommand { get; }
}

//// <summary>A card that gives a picture to an album or an artist: it shows the saved picture, a busy state and the outcome of the last attempt.</summary>
public abstract partial class PictureCardItem : ObservableObject
{
    private readonly LibraryHealthTexts _texts;
    private readonly Func<string> _picturePath;
    private readonly Action _onPictureSaved;

    /// <summary>Creates the card.</summary>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="picturePath">Gives the path of the picture file once saved.</param>
    /// <param name="onPictureSaved">Runs each time a picture was saved.</param>
    protected PictureCardItem(LibraryHealthTexts texts, Func<string> picturePath, Action onPictureSaved)
    {
        _texts = texts;
        _picturePath = picturePath;
        _onPictureSaved = onPictureSaved;
        AddPictureText = texts.Get(LibraryHealthTextKeys.AddPictureTip);
    }

    /// <summary>Gets the tooltip of the picture area, which opens the file picker.</summary>
    public string AddPictureText { get; }

    /// <summary>Gets whether a picture was saved from this card.</summary>
    [ObservableProperty]
    public partial bool HasPicture { get; set; }

    /// <summary>Gets the path of the saved picture.</summary>
    [ObservableProperty]
    public partial string? PicturePath { get; set; }

    /// <summary>Gets a number that changes each time a picture is saved, so the card reloads the file.</summary>
    [ObservableProperty]
    public partial int PictureVersion { get; set; }

    /// <summary>Gets whether a search, a download or a save is running.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    /// <summary>Gets the message of the last attempt, empty when there is nothing to say.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string StatusText { get; set; } = string.Empty;

    /// <summary>Gets whether a message is shown.</summary>
    public bool HasStatus => StatusText.Length > 0;

    /// <summary>Shows that a drop held nothing a picture can be read from.</summary>
    public void ReportNothingDropped() => Show(EPictureSaveResult.NothingDropped);

    /// <summary>Runs an attempt with the busy state on, then shows its outcome.</summary>
    /// <param name="attempt">The attempt.</param>
    /// <returns>A task that ends with the attempt.</returns>
    protected async Task RunAsync(Func<Task<EPictureSaveResult>> attempt)
    {
        IsBusy = true;
        StatusText = string.Empty;

        try
        {
            Show(await attempt());
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Show(EPictureSaveResult result)
    {
        if (result == EPictureSaveResult.Saved)
        {
            PicturePath = _picturePath();
            PictureVersion++;
            HasPicture = true;
            StatusText = string.Empty;
            _onPictureSaved();

            return;
        }

        StatusText = result switch
        {
            EPictureSaveResult.BrowserOpened => _texts.Get(LibraryHealthTextKeys.StatusBrowserOpened),
            EPictureSaveResult.FolderMissing => _texts.Get(LibraryHealthTextKeys.StatusFolderMissing),
            EPictureSaveResult.DownloadFailed => _texts.Get(LibraryHealthTextKeys.StatusDownloadFailed),
            EPictureSaveResult.NotAnImage => _texts.Get(LibraryHealthTextKeys.StatusNotAnImage),
            EPictureSaveResult.NothingDropped => _texts.Get(LibraryHealthTextKeys.StatusNothingDropped),
            EPictureSaveResult.Failed => _texts.Get(LibraryHealthTextKeys.StatusFailed),
            _ => string.Empty
        };
    }
}

/// <summary>An album whose folder has no cover.</summary>
public sealed class MissingCoverItem : PictureCardItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="album">The album.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the card.</param>
    /// <param name="onPictureSaved">Runs each time a cover was saved.</param>
    public MissingCoverItem(MissingCoverAlbum album, LibraryHealthTexts texts, ILibraryHealthActions actions, Action onPictureSaved)
        : base(texts, () => actions.GetAlbumPicturePath(album.AlbumPath), onPictureSaved)
    {
        MissingText = texts.Get(LibraryHealthTextKeys.CoverMissing);
        OpenAlbumText = texts.Get(LibraryHealthTextKeys.OpenAlbumTip);
        OpenFolderText = texts.Get(LibraryHealthTextKeys.OpenFolderTip);
        AlbumId = album.AlbumId;
        AlbumPath = album.AlbumPath;
        Name = album.Name;
        ArtistName = string.IsNullOrWhiteSpace(album.ArtistName) ? LibraryHealthTexts.Dash : album.ArtistName;
        AddPictureCommand = new AsyncRelayCommand(() => RunAsync(() => actions.AddAlbumPictureAsync(album.AlbumId, album.AlbumPath)));
        SearchPictureCommand = new AsyncRelayCommand(() => RunAsync(() => actions.SearchAlbumPictureAsync(album.AlbumId, album.AlbumPath, album.Name, album.ArtistName)));
        DropPictureCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<DroppedPicture>(picture => picture is null ? Task.CompletedTask : RunAsync(() => actions.SaveDroppedAlbumPictureAsync(album.AlbumId, album.AlbumPath, picture)));
        OpenAlbumCommand = new RelayCommand(() => actions.OpenAlbum(album.AlbumId));
        OpenFolderCommand = new AsyncRelayCommand(async () => _ = await actions.OpenAlbumFolderAsync(album.AlbumPath));
    }

    public long AlbumId { get; }

    public string AlbumPath { get; }

    public string Name { get; }

    public string ArtistName { get; }

    /// <summary>Tells whether the album or the artist name contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the card is kept.</returns>
    public bool Matches(string search) => LibraryHealthSearch.Matches(search, Name, ArtistName);

    /// <summary>Gets the accessible name of the "cover missing" placeholder.</summary>
    public string MissingText { get; }

    /// <summary>Gets the tooltip of the button that opens the album.</summary>
    public string OpenAlbumText { get; }

    /// <summary>Gets the tooltip of the button that opens the album folder.</summary>
    public string OpenFolderText { get; }

    public IAsyncRelayCommand AddPictureCommand { get; }

    public IAsyncRelayCommand SearchPictureCommand { get; }

    /// <summary>Gets the command that saves a picture dropped on the card.</summary>
    public IAsyncRelayCommand<DroppedPicture> DropPictureCommand { get; }

    public IRelayCommand OpenAlbumCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }
}

// <summary>A track or an album with a missing tag.</summary>
public sealed class IncompleteTagRowItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="item">The report row.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    public IncompleteTagRowItem(IncompleteTagItem item, LibraryHealthTexts texts, ILibraryHealthActions actions)
    {
        Kind = item.Kind;
        IsAlbum = item.IsAlbum;
        Title = string.IsNullOrWhiteSpace(item.Title) ? LibraryHealthTexts.Dash : item.Title;
        Album = string.IsNullOrWhiteSpace(item.AlbumName) ? LibraryHealthTexts.Dash : item.AlbumName;
        Artist = string.IsNullOrWhiteSpace(item.ArtistName) ? LibraryHealthTexts.Dash : item.ArtistName;
        OpenText = texts.Get(item.IsAlbum ? LibraryHealthTextKeys.FixAlbum : LibraryHealthTextKeys.FixTrack);
        OpenFolderText = texts.Get(LibraryHealthTextKeys.OpenFolderTip);
        OpenCommand = new RelayCommand(
            () =>
            {
                if (item.IsAlbum)
                    actions.OpenAlbum(item.AlbumId!.Value);
                else
                    actions.OpenTrack(item.TrackId!.Value);
            },
            () => item.IsAlbum ? item.AlbumId.HasValue : item.TrackId.HasValue);
        OpenFolderCommand = new AsyncRelayCommand(
            async () => _ = await (item.IsAlbum ? actions.OpenAlbumFolderAsync(item.Path!) : actions.RevealFileAsync(item.Path!)),
            () => !string.IsNullOrWhiteSpace(item.Path));
    }

    public EIncompleteTagKind Kind { get; }

    public bool IsAlbum { get; }

    /// <summary>Gets the track title, a dash for an album row.</summary>
    public string Title { get; }

    public string Album { get; }

    public string Artist { get; }

    /// <summary>Tells whether the title, the album or the artist contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the row is kept.</returns>
    public bool Matches(string search) => LibraryHealthSearch.Matches(search, Title, Album, Artist);

    /// <summary>Gets the text of the button that opens the track or the album.</summary>
    public string OpenText { get; }

    /// <summary>Gets the tooltip of the icon-only button that opens the folder.</summary>
    public string OpenFolderText { get; }

    public IRelayCommand OpenCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }
}

//// <summary>An artist with albums but no photo.</summary>
public sealed class ArtistWithoutPhotoItem : PictureCardItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="artist">The artist.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the card.</param>
    /// <param name="onPictureSaved">Runs each time a photo was saved.</param>
    public ArtistWithoutPhotoItem(ArtistWithoutPhoto artist, LibraryHealthTexts texts, ILibraryHealthActions actions, Action onPictureSaved)
        : base(texts, () => actions.GetArtistPicturePath(artist.Name), onPictureSaved)
    {
        ArtistId = artist.ArtistId;
        Name = artist.Name;
        Info = texts.AlbumCount(artist.AlbumCount);
        MissingText = texts.Get(LibraryHealthTextKeys.PhotoMissing);
        OpenArtistText = texts.Get(LibraryHealthTextKeys.OpenArtistTip);
        AddPictureCommand = new AsyncRelayCommand(() => RunAsync(() => actions.AddArtistPictureAsync(artist.ArtistId, artist.Name)));
        SearchPictureCommand = new AsyncRelayCommand(() => RunAsync(() => actions.SearchArtistPictureAsync(artist.ArtistId, artist.Name)));
        DropPictureCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<DroppedPicture>(picture => picture is null ? Task.CompletedTask : RunAsync(() => actions.SaveDroppedArtistPictureAsync(artist.ArtistId, artist.Name, picture)));
        OpenArtistCommand = new RelayCommand(() => actions.OpenArtist(artist.ArtistId));
    }

    public long ArtistId { get; }

    public string Name { get; }

    /// <summary>Gets the album count, for example "6 albums".</summary>
    public string Info { get; }

    /// <summary>Tells whether the artist name contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the card is kept.</returns>
    public bool Matches(string search) => LibraryHealthSearch.Matches(search, Name);

    /// <summary>Gets the accessible name of the "photo missing" placeholder.</summary>
    public string MissingText { get; }

    /// <summary>Gets the tooltip of the button that opens the artist.</summary>
    public string OpenArtistText { get; }

    public IAsyncRelayCommand AddPictureCommand { get; }

    public IAsyncRelayCommand SearchPictureCommand { get; }

    /// <summary>Gets the command that saves a picture dropped on the card.</summary>
    public IAsyncRelayCommand<DroppedPicture> DropPictureCommand { get; }

    public IRelayCommand OpenArtistCommand { get; }
}

/// <summary>
/// One consistency issue between the library database and the files: a moved album folder, a wrong album track count,
/// a playlist pointing to deleted tracks or a track whose file is gone.
/// </summary>
public sealed partial class ConsistencyIssueItem : ObservableObject
{
    private readonly LibraryHealthTexts _texts;
    private readonly Func<Task<bool?>>? _fix;
    private readonly string _fixedText;
    private readonly Action _onFixed;

    private ConsistencyIssueItem(EConsistencyFilter kind, long id, LibraryHealthTexts texts, Func<Task<bool?>>? fix, string fixedText, Action open, Func<Task>? openFolder, Action onFixed)
    {
        Kind = kind;
        Id = id;
        _texts = texts;
        _fix = fix;
        _fixedText = fixedText;
        _onFixed = onFixed;
        HasFolder = openFolder is not null;
        OpenFolderText = texts.Get(LibraryHealthTextKeys.OpenFolderTip);
        FixCommand = new AsyncRelayCommand(FixAsync, () => CanFix && !IsFixed);
        OpenCommand = new RelayCommand(open);
        OpenFolderCommand = new AsyncRelayCommand(() => openFolder?.Invoke() ?? Task.CompletedTask, () => HasFolder);
    }

    /// <summary>Creates the row of an album whose stored folder holds none of its tracks.</summary>
    /// <param name="folder">The album and the folder of its tracks.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    /// <param name="onFixed">Runs once the issue is fixed.</param>
    /// <returns>The row.</returns>
    public static ConsistencyIssueItem ForMovedFolder(MovedAlbumFolder folder, LibraryHealthTexts texts, ILibraryHealthActions actions, Action onFixed)
    {
        var newFolder = folder.NewFolder;
        Func<Task<bool?>>? fix = newFolder is null ? null : async () => await actions.RelocateAlbumFolderAsync(folder.AlbumId, newFolder);
        Func<Task>? openFolder = newFolder is null ? null : async () => _ = await actions.OpenAlbumFolderAsync(newFolder);

        return new ConsistencyIssueItem(EConsistencyFilter.Folders, folder.AlbumId, texts, fix, texts.Get(LibraryHealthTextKeys.FolderFixed), () => actions.OpenAlbum(folder.AlbumId), openFolder, onFixed)
        {
            Title = folder.Name,
            Subtitle = OrDash(folder.ArtistName),
            FromLabel = texts.Get(LibraryHealthTextKeys.LabelOldFolder),
            FromText = OrDash(folder.AlbumPath),
            ToLabel = texts.Get(LibraryHealthTextKeys.LabelNewFolder),
            ToText = newFolder ?? texts.Get(LibraryHealthTextKeys.FolderNoTarget),
            OpenText = texts.Get(LibraryHealthTextKeys.OpenAlbum)
        };
    }

    /// <summary>Creates the row of an album whose stored track count is wrong.</summary>
    /// <param name="mismatch">The album and its counts.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    /// <param name="onFixed">Runs once the issue is fixed.</param>
    /// <returns>The row.</returns>
    public static ConsistencyIssueItem ForTrackCount(AlbumTrackCountMismatch mismatch, LibraryHealthTexts texts, ILibraryHealthActions actions, Action onFixed)
    {
        Func<Task>? openFolder = string.IsNullOrWhiteSpace(mismatch.AlbumPath) ? null : async () => _ = await actions.OpenAlbumFolderAsync(mismatch.AlbumPath);

        return new ConsistencyIssueItem(EConsistencyFilter.TrackCounts, mismatch.AlbumId, texts, async () => await actions.RecountAlbumTracksAsync([mismatch.AlbumId]), texts.Get(LibraryHealthTextKeys.IssueFixed), () => actions.OpenAlbum(mismatch.AlbumId), openFolder, onFixed)
        {
            Title = mismatch.Name,
            Subtitle = OrDash(mismatch.ArtistName),
            FromLabel = texts.Get(LibraryHealthTextKeys.LabelStoredCount),
            FromText = texts.TrackCount(mismatch.StoredCount),
            ToLabel = texts.Get(LibraryHealthTextKeys.LabelActualCount),
            ToText = texts.TrackCount(mismatch.ActualCount),
            OpenText = texts.Get(LibraryHealthTextKeys.OpenAlbum)
        };
    }

    /// <summary>Creates the row of a playlist holding entries whose track no longer exists.</summary>
    /// <param name="playlist">The playlist and its count of such entries.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    /// <param name="onFixed">Runs once the issue is fixed.</param>
    /// <returns>The row.</returns>
    public static ConsistencyIssueItem ForPlaylist(PlaylistWithMissingTracks playlist, LibraryHealthTexts texts, ILibraryHealthActions actions, Action onFixed)
    {
        return new ConsistencyIssueItem(EConsistencyFilter.Playlists, playlist.PlaylistId, texts, async () => await actions.RemoveMissingPlaylistEntriesAsync([playlist.PlaylistId]), texts.Get(LibraryHealthTextKeys.IssueFixed), () => actions.OpenPlaylist(playlist.PlaylistId), null, onFixed)
        {
            Title = playlist.Name,
            ToLabel = texts.Get(LibraryHealthTextKeys.LabelMissingEntries),
            ToText = LibraryHealthTexts.Number(playlist.MissingCount),
            OpenText = texts.Get(LibraryHealthTextKeys.OpenPlaylist)
        };
    }

    /// <summary>Creates the row of a track whose file is gone. Its fix asks for a confirmation first.</summary>
    /// <param name="file">The track and its file.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the row.</param>
    /// <param name="onFixed">Runs once the issue is fixed.</param>
    /// <param name="reanalyze">Runs the analysis again when the track was kept.</param>
    /// <returns>The row.</returns>
    public static ConsistencyIssueItem ForMissingFile(MissingTrackFile file, LibraryHealthTexts texts, ILibraryHealthActions actions, Action onFixed, Func<Task> reanalyze)
    {
        return new ConsistencyIssueItem(EConsistencyFilter.MissingFiles, file.TrackId, texts, () => RemoveTracksAsync([file.TrackId], texts, actions, reanalyze), texts.Get(LibraryHealthTextKeys.IssueFixed), () => actions.OpenTrack(file.TrackId), null, onFixed)
        {
            Title = file.Title,
            Subtitle = string.Join(" · ", new[] { file.ArtistName, file.AlbumName }.Where(part => !string.IsNullOrWhiteSpace(part))),
            FromLabel = texts.Get(LibraryHealthTextKeys.LabelMissingFile),
            FromText = file.Path,
            OpenText = texts.Get(LibraryHealthTextKeys.OpenTrack)
        };
    }

    /// <summary>
    /// Asks for a confirmation, then removes tracks whose file is gone. When some tracks were kept, because their file
    /// is back or their drive is gone, the analysis runs again so the list shows what is left.
    /// </summary>
    /// <param name="trackIds">The tracks.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions.</param>
    /// <param name="reanalyze">Runs the analysis again.</param>
    /// <returns>
    /// <see langword="null"/> when the user cancelled or the list is rebuilt, otherwise whether every track was removed.
    /// </returns>
    public static async Task<bool?> RemoveTracksAsync(IReadOnlyList<long> trackIds, LibraryHealthTexts texts, ILibraryHealthActions actions, Func<Task> reanalyze)
    {
        var confirmed = await actions.ConfirmAsync(
            texts.Get(LibraryHealthTextKeys.ConfirmRemoveTitle),
            texts.Format(LibraryHealthTextKeys.ConfirmRemoveText, LibraryHealthTexts.Number(trackIds.Count)),
            texts.Get(LibraryHealthTextKeys.ConfirmRemoveButton),
            texts.Get(LibraryHealthTextKeys.CancelButton));

        if (!confirmed)
            return null;

        var removed = await actions.RemoveMissingTracksAsync(trackIds);

        if (removed is null)
            return false;

        if (removed.Value < trackIds.Count)
        {
            await reanalyze();
            return null;
        }

        return true;
    }

    public EConsistencyFilter Kind { get; }

    /// <summary>Gets the id of the album, the playlist or the track of the issue.</summary>
    public long Id { get; }

    public string Title { get; private init; } = string.Empty;

    public string Subtitle { get; private init; } = string.Empty;

    /// <summary>Tells whether the title, the subtitle, or the current or expected value contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the row is kept.</returns>
    public bool Matches(string search) => LibraryHealthSearch.Matches(search, Title, Subtitle, FromText, ToText);

    /// <summary>Gets the label of the value the database holds now.</summary>
    public string FromLabel { get; private init; } = string.Empty;

    /// <summary>Gets the value the database holds now, shown struck through; empty when there is none.</summary>
    public string FromText { get; private init; } = string.Empty;

    public bool HasFrom => FromText.Length > 0;

    /// <summary>Gets the label of the value found on disk or in the tracks.</summary>
    public string ToLabel { get; private init; } = string.Empty;

    /// <summary>Gets the value found on disk or in the tracks; empty when there is none.</summary>
    public string ToText { get; private init; } = string.Empty;

    public bool HasTo => ToText.Length > 0;

    /// <summary>Gets the text of the button that opens the album, the playlist or the track.</summary>
    public string OpenText { get; private init; } = string.Empty;

    /// <summary>Gets the tooltip of the icon-only button that opens the folder.</summary>
    public string OpenFolderText { get; }

    /// <summary>Gets whether the issue has a fix.</summary>
    public bool CanFix => _fix is not null;

    /// <summary>Gets whether the row has a folder to open.</summary>
    public bool HasFolder { get; }

    /// <summary>Gets whether the issue was fixed.</summary>
    [ObservableProperty]
    public partial bool IsFixed { get; set; }

    /// <summary>Gets the message of the last fix, empty before any.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string StatusText { get; set; } = string.Empty;

    /// <summary>Gets whether a message is shown.</summary>
    public bool HasStatus => StatusText.Length > 0;

    public IAsyncRelayCommand FixCommand { get; }

    public IRelayCommand OpenCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }

    /// <summary>Shows the outcome of a fix applied to this row, alone or with others.</summary>
    /// <param name="outcome"><see langword="null"/> when the user cancelled, otherwise whether the fix was applied.</param>
    public void ShowOutcome(bool? outcome)
    {
        if (outcome is null)
            return;

        if (outcome.Value)
        {
            IsFixed = true;
            StatusText = _fixedText;
            _onFixed();
        }
        else
        {
            StatusText = _texts.Get(LibraryHealthTextKeys.FixFailed);
        }
    }

    partial void OnIsFixedChanged(bool value) => FixCommand.NotifyCanExecuteChanged();

    private async Task FixAsync()
    {
        if (_fix is null || IsFixed)
            return;

        ShowOutcome(await _fix());
    }

    private static string OrDash(string? text) => string.IsNullOrWhiteSpace(text) ? LibraryHealthTexts.Dash : text;
}

/// <summary>One name of a group of close artist names.</summary>
public sealed class ArtistNameItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="entry">The artist.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the name.</param>
    /// <param name="isNamedInBiography">Whether the biographies write this name, and only this one, of the group.</param>
    public ArtistNameItem(ArtistNameEntry entry, LibraryHealthTexts texts, ILibraryHealthActions actions, bool isNamedInBiography = false)
    {
        ArtistId = entry.ArtistId;
        Name = entry.Name;
        TrackCount = entry.TrackCount;
        HasRenamePending = !string.IsNullOrEmpty(entry.RenamePendingFrom);
        IsNamedInBiography = isNamedInBiography;
        BiographyBadge = isNamedInBiography ? texts.Get(LibraryHealthTextKeys.NamedInBiography) : string.Empty;
        Info = texts.TrackCount(entry.TrackCount);
        OpenCommand = new RelayCommand(() => actions.OpenArtist(entry.ArtistId));
    }

    public long ArtistId { get; }

    public string Name { get; }

    public int TrackCount { get; }

    public bool HasRenamePending { get; }

    /// <summary>Gets whether the biographies write this name, and only this one, of the group: it is likely the right spelling.</summary>
    public bool IsNamedInBiography { get; }

    /// <summary>Gets the badge shown when <see cref="IsNamedInBiography"/> is true, empty otherwise.</summary>
    public string BiographyBadge { get; }

    /// <summary>Gets the track count, for example "45 pistes".</summary>
    public string Info { get; }

    public IRelayCommand OpenCommand { get; }
}

/// <summary>Artists whose names are the same once normalized, or one letter apart.</summary>
public sealed class ArtistNameGroupItem
{
    private readonly ILibraryHealthActions _actions;

    /// <summary>Creates the item.</summary>
    /// <param name="group">The group.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the group.</param>
    /// <param name="onMerged">Runs once a merge was applied.</param>
    public ArtistNameGroupItem(ArtistNameGroup group, LibraryHealthTexts texts, ILibraryHealthActions actions, Func<Task> onMerged)
    {
        _actions = actions;
        IsProbable = group.Match == EArtistNameMatch.Probable;
        Badge = texts.Get(IsProbable ? LibraryHealthTextKeys.BadgeProbable : LibraryHealthTextKeys.BadgeToCheck);
        Names = [.. group.Artists
            .OrderByDescending(artist => artist.ArtistId == group.BiographyNamedArtistId)
            .ThenByDescending(artist => artist.TrackCount)
            .ThenBy(artist => artist.Name, StringComparer.OrdinalIgnoreCase)
            .Select(artist => new ArtistNameItem(artist, texts, actions, artist.ArtistId == group.BiographyNamedArtistId))];
        MergeTooltip = BuildTooltip(texts);
        MergeCommand = new AsyncRelayCommand(async () =>
        {
            var first = Names[0];
            var second = Names[1];
            var pending = first.HasRenamePending || second.HasRenamePending;

            if (await actions.MergeArtistsAsync(new ArtistMergeChoice(first.ArtistId, first.Name), new ArtistMergeChoice(second.ArtistId, second.Name), pending))
                await onMerged();
        }, CanMerge);
    }

    /// <summary>Gets whether the match is probable (true) or to check (false).</summary>
    public bool IsProbable { get; }

    public string Badge { get; }

    /// <summary>
    /// Gets the names: the one the biographies write first, then the most played. The first two are the ones the merge offers,
    /// and the first one is the artist the merge keeps by default.
    /// </summary>
    public IReadOnlyList<ArtistNameItem> Names { get; }

    /// <summary>Tells whether one of the names contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <returns>True when the group is kept.</returns>
    public bool Matches(string search) => Names.Any(name => LibraryHealthSearch.Matches(search, name.Name));

    /// <summary>Gets why the merge is unavailable; null when it is available, so no tooltip shows.</summary>
    public string? MergeTooltip { get; }

    public IAsyncRelayCommand MergeCommand { get; }

    private bool CanMerge()
    {
        return Names.Count >= 2 && _actions.CanMerge && !Names[0].HasRenamePending && !Names[1].HasRenamePending;
    }

    private string? BuildTooltip(LibraryHealthTexts texts)
    {
        if (!_actions.CanMerge)
            return texts.Get(LibraryHealthTextKeys.MergeDisabled);

        return Names.Take(2).Any(name => name.HasRenamePending) ? texts.Get(LibraryHealthTextKeys.MergePending) : null;
    }
}