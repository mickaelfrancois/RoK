namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>Removes from playlists the entries whose track no longer exists.</summary>
/// <param name="PlaylistIds">The playlists.</param>
public sealed record RemoveMissingPlaylistEntriesRequest(IReadOnlyList<long> PlaylistIds) : IRequest<Result<int>>;