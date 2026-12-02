using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.LibraryHealth;
using AsyncRelayCommand = CommunityToolkit.Mvvm.Input.AsyncRelayCommand;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>The four lists of the library health screen.</summary>
public enum ELibraryHealthSection
{
    Duplicates,
    Covers,
    Tags,
    Artists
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

    public IAsyncRelayCommand PlayCommand { get; }

    public IRelayCommand OpenAlbumCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }
}

/// <summary>A duplicate group: tracks with the same artist, title and duration.</summary>
public sealed class DuplicateGroupItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="group">The group.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the rows.</param>
    public DuplicateGroupItem(DuplicateGroup group, LibraryHealthTexts texts, ILibraryHealthActions actions)
    {
        Title = group.Title;
        Category = group.Category;
        ArtistId = group.ArtistId;
        Subtitle = texts.GroupSubtitle(group.ArtistName, group.Files.Count, group.Category);
        Files = [.. group.Files.Select(file => new DuplicateFileItem(file, texts, actions))];
        OpenArtistCommand = new RelayCommand(() => actions.OpenArtist(group.ArtistId));
    }

    public string Title { get; }

    public string Subtitle { get; }

    public EDuplicateCategory Category { get; }

    public long ArtistId { get; }

    public IReadOnlyList<DuplicateFileItem> Files { get; }

    public IRelayCommand OpenArtistCommand { get; }
}

/// <summary>An album whose folder has no cover.</summary>
public sealed class MissingCoverItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="album">The album.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the card.</param>
    /// <param name="onPictureAdded">Runs once a cover was saved.</param>
    public MissingCoverItem(MissingCoverAlbum album, LibraryHealthTexts texts, ILibraryHealthActions actions, Action<MissingCoverItem> onPictureAdded)
    {
        MissingText = texts.Get(LibraryHealthTextKeys.CoverMissing);
        AlbumId = album.AlbumId;
        AlbumPath = album.AlbumPath;
        Name = album.Name;
        ArtistName = string.IsNullOrWhiteSpace(album.ArtistName) ? LibraryHealthTexts.Dash : album.ArtistName;
        AddPictureCommand = new AsyncRelayCommand(async () =>
        {
            if (await actions.AddAlbumPictureAsync(album.AlbumId, album.AlbumPath))
                onPictureAdded(this);
        });
        OpenAlbumCommand = new RelayCommand(() => actions.OpenAlbum(album.AlbumId));
        OpenFolderCommand = new AsyncRelayCommand(async () => _ = await actions.OpenAlbumFolderAsync(album.AlbumPath));
    }

    public long AlbumId { get; }

    public string AlbumPath { get; }

    public string Name { get; }

    public string ArtistName { get; }

    /// <summary>Gets the accessible name of the "cover missing" placeholder.</summary>
    public string MissingText { get; }

    public IAsyncRelayCommand AddPictureCommand { get; }

    public IRelayCommand OpenAlbumCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }
}

/// <summary>A track or an album with a missing tag.</summary>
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

    /// <summary>Gets the text of the button that opens the track or the album.</summary>
    public string OpenText { get; }

    public IRelayCommand OpenCommand { get; }

    public IAsyncRelayCommand OpenFolderCommand { get; }
}

/// <summary>An artist with albums but no photo.</summary>
public sealed class ArtistWithoutPhotoItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="artist">The artist.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the card.</param>
    /// <param name="onPictureAdded">Runs once a photo was saved.</param>
    public ArtistWithoutPhotoItem(ArtistWithoutPhoto artist, LibraryHealthTexts texts, ILibraryHealthActions actions, Action<ArtistWithoutPhotoItem> onPictureAdded)
    {
        ArtistId = artist.ArtistId;
        Name = artist.Name;
        Info = texts.AlbumCount(artist.AlbumCount);
        MissingText = texts.Get(LibraryHealthTextKeys.PhotoMissing);
        AddPictureCommand = new AsyncRelayCommand(async () =>
        {
            if (await actions.AddArtistPictureAsync(artist.ArtistId, artist.Name))
                onPictureAdded(this);
        });
        OpenArtistCommand = new RelayCommand(() => actions.OpenArtist(artist.ArtistId));
    }

    public long ArtistId { get; }

    public string Name { get; }

    /// <summary>Gets the album count, for example "6 albums".</summary>
    public string Info { get; }

    /// <summary>Gets the accessible name of the "photo missing" placeholder.</summary>
    public string MissingText { get; }

    public IAsyncRelayCommand AddPictureCommand { get; }

    public IRelayCommand OpenArtistCommand { get; }
}

/// <summary>One name of a group of close artist names.</summary>
public sealed class ArtistNameItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="entry">The artist.</param>
    /// <param name="texts">Builds the texts.</param>
    /// <param name="actions">The actions of the name.</param>
    public ArtistNameItem(ArtistNameEntry entry, LibraryHealthTexts texts, ILibraryHealthActions actions)
    {
        ArtistId = entry.ArtistId;
        Name = entry.Name;
        TrackCount = entry.TrackCount;
        HasRenamePending = !string.IsNullOrEmpty(entry.RenamePendingFrom);
        Info = texts.TrackCount(entry.TrackCount);
        OpenCommand = new RelayCommand(() => actions.OpenArtist(entry.ArtistId));
    }

    public long ArtistId { get; }

    public string Name { get; }

    public int TrackCount { get; }

    public bool HasRenamePending { get; }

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
            .OrderByDescending(artist => artist.TrackCount)
            .ThenBy(artist => artist.Name, StringComparer.OrdinalIgnoreCase)
            .Select(artist => new ArtistNameItem(artist, texts, actions))];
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

    /// <summary>Gets the names, the most played first. The first two are the ones the merge offers.</summary>
    public IReadOnlyList<ArtistNameItem> Names { get; }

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