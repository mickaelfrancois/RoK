using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>
/// Computes what replacing an album by a rip would do. Writes nothing.
/// </summary>
/// <param name="AlbumId">The library album.</param>
/// <param name="RipFolder">Folder of the rip.</param>
/// <param name="ForcedPairings">Track id to ripped file path chosen by the user; a null path keeps the current track.</param>
/// <param name="CachedRips">Files already read from the folder, to skip reading it again.</param>
/// <param name="ReplaceWholeAlbum">Whether the rip is taken as it is and the tracks without a ripped file are removed.</param>
public sealed record PreviewAlbumReplacementRequest(
    long AlbumId,
    string RipFolder,
    IReadOnlyDictionary<long, string?> ForcedPairings,
    RipFolderContent? CachedRips = null,
    bool ReplaceWholeAlbum = false) : IRequest<Result<AlbumReplacementPreview>>;