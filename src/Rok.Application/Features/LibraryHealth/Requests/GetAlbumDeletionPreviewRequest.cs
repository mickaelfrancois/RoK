using Rok.Application.Features.LibraryHealth.Deletion;

namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>
/// Computes what deleting an album would send to the Recycle Bin and what the library would lose. Writes nothing.
/// </summary>
/// <param name="AlbumId">The album.</param>
public sealed record GetAlbumDeletionPreviewRequest(long AlbumId) : IRequest<Result<AlbumDeletionPreview>>;