using Rok.Application.Features.LibraryHealth.Rows;

namespace Rok.Application.Interfaces.Repositories;

/// <summary>
/// Read-only access to the flat rows used by the library health analysis. Implementations must be safe to call
/// from any thread: each call uses its own short-lived database connection and only reads.
/// </summary>
public interface ILibraryHealthRepository
{
    /// <summary>Gets every track with its artist name and the flags of its album.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One row per track.</returns>
    Task<IReadOnlyList<HealthTrackRow>> GetTracksAsync(CancellationToken ct);

    /// <summary>Gets every album with its artist name.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One row per album.</returns>
    Task<IReadOnlyList<HealthAlbumRow>> GetAlbumsAsync(CancellationToken ct);

    /// <summary>Gets every artist with its track and album counts computed from the child tables.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One row per artist.</returns>
    Task<IReadOnlyList<HealthArtistRow>> GetArtistsAsync(CancellationToken ct);

    /// <summary>Gets the biographies of some artists.</summary>
    /// <param name="artistIds">The artists.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The biography of each artist that has one, by artist id.</returns>
    Task<IReadOnlyDictionary<long, string>> GetArtistBiographiesAsync(IReadOnlyCollection<long> artistIds, CancellationToken ct);

    /// <summary>Gets the playlists holding entries whose track no longer exists.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One row per playlist with at least one such entry.</returns>
    Task<IReadOnlyList<HealthPlaylistRow>> GetPlaylistsWithMissingTracksAsync(CancellationToken ct);
}