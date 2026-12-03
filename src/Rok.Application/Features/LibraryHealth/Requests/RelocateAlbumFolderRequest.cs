namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>Points an album to the folder its tracks are in now, after the folder was renamed or moved outside the app.</summary>
/// <param name="AlbumId">The album.</param>
/// <param name="Folder">The folder that holds its tracks.</param>
public sealed record RelocateAlbumFolderRequest(long AlbumId, string Folder) : IRequest<Result>;