using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>
/// Replaces the files of an album by a rip, then starts an import to read the new files.
/// The plan is rebuilt first and must match the key the user confirmed.
/// </summary>
/// <param name="AlbumId">The library album.</param>
/// <param name="RipFolder">Folder of the rip.</param>
/// <param name="ForcedPairings">Track id to ripped file path chosen by the user; a null path keeps the current track.</param>
/// <param name="AlbumName">Album name the user chose, null to take the rip's name.</param>
/// <param name="ConfirmedKey">Plan key shown to the user in the preview.</param>
/// <param name="CopyCover">Whether the rip cover replaces the album cover.</param>
/// <param name="ReplaceWholeAlbum">Whether the rip is taken as it is and the tracks without a ripped file are removed.</param>
public sealed record ReplaceAlbumFromRipRequest(
    long AlbumId,
    string RipFolder,
    IReadOnlyDictionary<long, string?> ForcedPairings,
    string? AlbumName,
    string ConfirmedKey,
    bool CopyCover = false,
    bool ReplaceWholeAlbum = false) : IRequest<Result<AlbumReplacementOutcome>>;