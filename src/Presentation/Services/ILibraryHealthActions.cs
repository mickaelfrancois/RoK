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
    /// <returns><see langword="true"/> when a cover was saved; <see langword="false"/> when the user cancelled or the save failed.</returns>
    Task<bool> AddAlbumPictureAsync(long albumId, string albumPath);

    /// <summary>Lets the user pick a photo, saves it for the artist and tells the app.</summary>
    /// <param name="artistId">The artist that gets the photo.</param>
    /// <param name="artistName">The name of the artist.</param>
    /// <returns><see langword="true"/> when a photo was saved; <see langword="false"/> when the user cancelled or the save failed.</returns>
    Task<bool> AddArtistPictureAsync(long artistId, string artistName);

    /// <summary>Gets whether the merge of two artists is available (writing tags is on).</summary>
    bool CanMerge { get; }

    /// <summary>Opens the existing merge dialog with both artists chosen and, once confirmed, tells the app what changed.</summary>
    /// <param name="first">The artist that stays by default.</param>
    /// <param name="second">The artist merged into the first.</param>
    /// <param name="anyRenamePending">Whether one of the two artists has an interrupted rename.</param>
    /// <returns><see langword="true"/> when a merge was applied.</returns>
    Task<bool> MergeArtistsAsync(ArtistMergeChoice first, ArtistMergeChoice second, bool anyRenamePending);
}