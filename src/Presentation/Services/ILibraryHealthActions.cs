using Rok.Application.Features.LibraryHealth.Deletion;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.ViewModels.LibraryHealth;

namespace Rok.Services;

/// <summary>The actions a row of the library health screen can trigger. Results are plain values so the view model stays free of UI types.</summary>
public interface ILibraryHealthActions
{
    /// <summary>Loads the track alone in the player and plays it.</summary>
    /// <param name="trackId">The track to play.</param>
    /// <returns><see langword="true"/> when the track was found and started.</returns>
    Task<bool> PlayTrackAsync(long trackId);

    /// <summary>Opens the track page.</summary>
    /// <param name="trackId">The track to show.</param>
    void OpenTrack(long trackId);

    /// <summary>Opens the album page.</summary>
    /// <param name="albumId">The album to show.</param>
    void OpenAlbum(long albumId);

    /// <summary>Opens the artist page.</summary>
    /// <param name="artistId">The artist to show.</param>
    void OpenArtist(long artistId);

    /// <summary>Opens the playlist page.</summary>
    /// <param name="playlistId">The playlist to show.</param>
    void OpenPlaylist(long playlistId);

    /// <summary>Opens the folder of an album in the file explorer.</summary>
    /// <param name="albumPath">The folder of the album.</param>
    /// <returns><see langword="true"/> when the folder was opened.</returns>
    Task<bool> OpenAlbumFolderAsync(string albumPath);

    /// <summary>Shows a track file selected in the file explorer.</summary>
    /// <param name="filePath">The path of the track file.</param>
    /// <returns><see langword="true"/> when the explorer was started.</returns>
    Task<bool> RevealFileAsync(string filePath);

    /// <summary>Lets the user pick a cover, saves it in the album folder and tells the app.</summary>
    /// <param name="albumId">The album that gets the cover.</param>
    /// <param name="albumPath">The folder of the album.</param>
    /// <returns>What happened; <see cref="EPictureSaveResult.Cancelled"/> covers both a cancelled pick and a failed copy.</returns>
    Task<EPictureSaveResult> AddAlbumPictureAsync(long albumId, string albumPath);

    /// <summary>Lets the user pick a photo, saves it for the artist and tells the app.</summary>
    /// <param name="artistId">The artist that gets the photo.</param>
    /// <param name="artistName">The name of the artist.</param>
    /// <returns>What happened; <see cref="EPictureSaveResult.Cancelled"/> covers both a cancelled pick and a failed copy.</returns>
    Task<EPictureSaveResult> AddArtistPictureAsync(long artistId, string artistName);

    /// <summary>Tries to download the cover of an album from the music data API; when it has none, opens a web image search in the browser.</summary>
    /// <param name="albumId">The album that gets the cover.</param>
    /// <param name="albumPath">The folder of the album.</param>
    /// <param name="albumName">The name of the album.</param>
    /// <param name="artistName">The name of the artist, when known.</param>
    /// <returns><see cref="EPictureSaveResult.Saved"/>, <see cref="EPictureSaveResult.BrowserOpened"/> or <see cref="EPictureSaveResult.FolderMissing"/>.</returns>
    Task<EPictureSaveResult> SearchAlbumPictureAsync(long albumId, string albumPath, string albumName, string? artistName);

    /// <summary>Tries to download the photo of an artist from the music data API; when it has none, opens a web image search in the browser.</summary>
    /// <param name="artistId">The artist that gets the photo.</param>
    /// <param name="artistName">The name of the artist.</param>
    /// <returns><see cref="EPictureSaveResult.Saved"/> or <see cref="EPictureSaveResult.BrowserOpened"/>.</returns>
    Task<EPictureSaveResult> SearchArtistPictureAsync(long artistId, string artistName);

    /// <summary>Gets the path of the cover file of an album.</summary>
    /// <param name="albumPath">The folder of the album.</param>
    /// <returns>The path of the cover file.</returns>
    string GetAlbumPicturePath(string albumPath);

    /// <summary>Gets the path of the photo file of an artist.</summary>
    /// <param name="artistName">The name of the artist.</param>
    /// <returns>The path of the photo file.</returns>
    string GetArtistPicturePath(string artistName);

    /// <summary>Saves a picture dropped on an album card as its cover and tells the app.</summary>
    /// <param name="albumId">The album that gets the cover.</param>
    /// <param name="albumPath">The folder of the album.</param>
    /// <param name="picture">The dropped picture.</param>
    /// <returns>What happened.</returns>
    Task<EPictureSaveResult> SaveDroppedAlbumPictureAsync(long albumId, string albumPath, DroppedPicture picture);

    /// <summary>Saves a picture dropped on an artist card as its photo and tells the app.</summary>
    /// <param name="artistId">The artist that gets the photo.</param>
    /// <param name="artistName">The name of the artist.</param>
    /// <param name="picture">The dropped picture.</param>
    /// <returns>What happened.</returns>
    Task<EPictureSaveResult> SaveDroppedArtistPictureAsync(long artistId, string artistName, DroppedPicture picture);

    /// <summary>Points an album to the folder its tracks are in now and tells the app.</summary>
    /// <param name="albumId">The album.</param>
    /// <param name="folder">The folder that holds its tracks.</param>
    /// <returns><see langword="true"/> when the album was updated.</returns>
    Task<bool> RelocateAlbumFolderAsync(long albumId, string folder);

    /// <summary>Recomputes the track count and the duration of albums and tells the app.</summary>
    /// <param name="albumIds">The albums.</param>
    /// <returns><see langword="true"/> when the albums were updated.</returns>
    Task<bool> RecountAlbumTracksAsync(IReadOnlyList<long> albumIds);

    /// <summary>Removes from playlists the entries whose track no longer exists and tells the app.</summary>
    /// <param name="playlistIds">The playlists.</param>
    /// <returns><see langword="true"/> when the playlists were cleaned.</returns>
    Task<bool> RemoveMissingPlaylistEntriesAsync(IReadOnlyList<long> playlistIds);

    /// <summary>Removes from the library the tracks whose file is gone and tells the app.</summary>
    /// <param name="trackIds">The tracks.</param>
    /// <returns>The number of tracks removed, lower when a file is back or unreachable; <see langword="null"/> when the removal failed.</returns>
    Task<int?> RemoveMissingTracksAsync(IReadOnlyList<long> trackIds);

    /// <summary>Asks the user to confirm an action.</summary>
    /// <param name="title">The title of the question.</param>
    /// <param name="message">What the action does.</param>
    /// <param name="confirmText">The text of the button that confirms.</param>
    /// <param name="cancelText">The text of the button that cancels.</param>
    /// <returns><see langword="true"/> when the user confirmed.</returns>
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);

    /// <summary>Computes what deleting the files of an album would send to the Recycle Bin and what the library would lose. Writes nothing.</summary>
    /// <param name="albumId">The album.</param>
    /// <returns>The preview, or the code of the refusal.</returns>
    Task<AlbumDeletionPreviewResult> PreviewAlbumDeletionAsync(long albumId);

    /// <summary>Sends the files of an album to the Recycle Bin, removes the tracks whose file is gone and tells the app.</summary>
    /// <param name="albumId">The album.</param>
    /// <param name="targets">The targets the user confirmed.</param>
    /// <returns>What was done, or the code of the refusal.</returns>
    Task<AlbumDeletionResult> DeleteAlbumFilesAsync(long albumId, IReadOnlyList<DeletionTarget> targets);

    /// <summary>Shows a message with a single button.</summary>
    /// <param name="title">The title.</param>
    /// <param name="message">The message.</param>
    /// <param name="closeText">The text of the button that closes the message.</param>
    /// <returns>A task that ends once the message is closed.</returns>
    Task ShowMessageAsync(string title, string message, string closeText);

    /// <summary>Turns on the writing of tags into the audio files and saves the options.</summary>
    /// <returns>A task that ends once the options are saved.</returns>
    Task EnableTagWritingAsync();

    /// <summary>Gets whether the merge of two artists is available (writing tags is on).</summary>
    bool CanMerge { get; }

    /// <summary>Opens the existing merge dialog with both artists chosen and, once confirmed, tells the app what changed.</summary>
    /// <param name="first">The artist that stays by default.</param>
    /// <param name="second">The artist merged into the first.</param>
    /// <param name="anyRenamePending">Whether one of the two artists has an interrupted rename.</param>
    /// <returns><see langword="true"/> when a merge was applied.</returns>
    Task<bool> MergeArtistsAsync(ArtistMergeChoice first, ArtistMergeChoice second, bool anyRenamePending);

    /// <summary>Gets the folder of the last rip the user picked, <see langword="null"/> when none was.</summary>
    string? LastReplaceAlbumFolder { get; }

    /// <summary>Lets the user pick the folder of a rip.</summary>
    /// <param name="lastFolder">The folder the picker opens on, when it still exists.</param>
    /// <returns>The folder, or <see langword="null"/> when the user cancelled.</returns>
    Task<string?> PickRipFolderAsync(string? lastFolder);

    /// <summary>Remembers the folder of the last rip the user picked, so the picker opens on it next time.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>A task that ends once the options are saved.</returns>
    Task SaveLastReplaceAlbumFolderAsync(string folder);

    /// <summary>Computes what replacing an album by a rip would do. Writes nothing.</summary>
    /// <param name="albumId">The album.</param>
    /// <param name="ripFolder">The folder of the rip.</param>
    /// <param name="forcedPairings">Track id to ripped file path chosen by the user; a null path keeps the current track.</param>
    /// <param name="cachedRips">The files already read from the folder, to skip reading it again.</param>
    /// <param name="replaceWholeAlbum">Whether the rip is taken as it is and the tracks without a ripped file are removed.</param>
    /// <returns>The preview, or the code of the refusal.</returns>
    Task<AlbumReplacementPreviewResult> PreviewReplacementAsync(long albumId, string ripFolder, IReadOnlyDictionary<long, string?> forcedPairings, RipFolderContent? cachedRips, bool replaceWholeAlbum);

    /// <summary>Replaces the files of an album by those of a rip, starts an import to read them and tells the app.</summary>
    /// <param name="albumId">The album.</param>
    /// <param name="ripFolder">The folder of the rip.</param>
    /// <param name="forcedPairings">Track id to ripped file path chosen by the user; a null path keeps the current track.</param>
    /// <param name="albumName">The album name the user chose, <see langword="null"/> to take the rip's name.</param>
    /// <param name="copyCover">Whether the rip cover replaces the album cover.</param>
    /// <param name="confirmedKey">The plan key of the preview the user confirmed.</param>
    /// <param name="replaceWholeAlbum">Whether the rip is taken as it is and the tracks without a ripped file are removed.</param>
    /// <returns>What was done, or the code of the refusal.</returns>
    Task<AlbumReplacementApplyResult> ReplaceAlbumAsync(long albumId, string ripFolder, IReadOnlyDictionary<long, string?> forcedPairings, string? albumName, bool copyCover, string confirmedKey, bool replaceWholeAlbum);

    /// <summary>Shows the dialog that replaces an album by a rip; the import button runs the replacement through the view model.</summary>
    /// <param name="viewModel">The view model of the dialog, already loaded.</param>
    /// <returns>A task that ends once the dialog is closed.</returns>
    Task ShowReplaceAlbumDialogAsync(ReplaceAlbumDialogViewModel viewModel);

    /// <summary>Runs a callback once, when the next library import ends. The subscription ends with the first end or when the token is disposed.</summary>
    /// <param name="onEnded">Runs on the UI thread.</param>
    /// <returns>The token that ends the subscription.</returns>
    IDisposable WatchLibraryImportEnd(Func<Task> onEnded);
}