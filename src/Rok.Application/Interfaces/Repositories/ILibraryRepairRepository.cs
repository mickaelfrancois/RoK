namespace Rok.Application.Interfaces.Repositories;

/// <summary>Writes the repairs offered by the library health screen. Each call runs in one transaction.</summary>
public interface ILibraryRepairRepository
{
    /// <summary>Recomputes the track count and the duration of albums from their tracks.</summary>
    /// <param name="albumIds">The albums.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of albums updated.</returns>
    Task<int> RecountAlbumsAsync(IReadOnlyCollection<long> albumIds, CancellationToken cancellationToken = default);

    /// <summary>Removes from playlists the entries whose track no longer exists, then recomputes their counters.</summary>
    /// <param name="playlistIds">The playlists.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of entries removed.</returns>
    Task<int> RemoveMissingPlaylistEntriesAsync(IReadOnlyCollection<long> playlistIds, CancellationToken cancellationToken = default);

    /// <summary>Counts the distinct playlists that contain at least one of the given tracks.</summary>
    /// <param name="trackIds">The tracks.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of distinct playlists.</returns>
    Task<int> CountPlaylistsOfTracksAsync(IReadOnlyCollection<long> trackIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// After tracks were deleted, deletes the given albums, artists and genres left without track and recomputes the
    /// counters of the others.
    /// </summary>
    /// <param name="albumIds">The albums of the deleted tracks.</param>
    /// <param name="artistIds">The artists of the deleted tracks.</param>
    /// <param name="genreIds">The genres of the deleted tracks.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that ends once the transaction is committed.</returns>
    Task RefreshAfterTrackRemovalAsync(IReadOnlyCollection<long> albumIds, IReadOnlyCollection<long> artistIds, IReadOnlyCollection<long> genreIds, CancellationToken cancellationToken = default);
}