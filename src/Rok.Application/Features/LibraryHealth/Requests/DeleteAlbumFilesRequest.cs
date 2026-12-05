using Rok.Application.Features.LibraryHealth.Deletion;

namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>
/// Sends the files of an album to the Recycle Bin, then removes from the database the tracks whose file is gone.
/// The plan is rebuilt first and must match the targets the user confirmed.
/// </summary>
/// <param name="AlbumId">The album.</param>
/// <param name="ConfirmedTargets">The targets shown to the user in the confirmation dialog.</param>
public sealed record DeleteAlbumFilesRequest(long AlbumId, IReadOnlyList<DeletionTarget> ConfirmedTargets) : IRequest<Result<AlbumDeletionOutcome>>;