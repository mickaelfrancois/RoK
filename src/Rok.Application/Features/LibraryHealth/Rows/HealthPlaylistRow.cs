namespace Rok.Application.Features.LibraryHealth.Rows;

/// <summary>Playlist holding entries whose track no longer exists in the library.</summary>
/// <param name="PlaylistId">The playlist.</param>
/// <param name="Name">The name of the playlist.</param>
/// <param name="MissingTrackCount">The number of its entries pointing to a deleted track.</param>
public sealed record HealthPlaylistRow(long PlaylistId, string Name, int MissingTrackCount);