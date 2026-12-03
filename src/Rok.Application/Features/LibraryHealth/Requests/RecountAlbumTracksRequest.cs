namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>Recomputes the track count and the duration of albums from their tracks.</summary>
/// <param name="AlbumIds">The albums.</param>
public sealed record RecountAlbumTracksRequest(IReadOnlyList<long> AlbumIds) : IRequest<Result<int>>;