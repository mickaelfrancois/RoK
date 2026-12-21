using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Genres.Merge;

/// <summary>
/// What merging a genre into another one would do, shown before the user confirms.
/// </summary>
/// <param name="SourceId">Id of the genre that disappears.</param>
/// <param name="SourceName">Name of the genre that disappears.</param>
/// <param name="TargetId">Id of the genre that stays.</param>
/// <param name="TargetName">Name of the genre that stays; it is the name written in the files.</param>
/// <param name="FileCount">Number of files whose genre tag will be rewritten.</param>
/// <param name="TrackCount">Number of tracks that move to the kept genre.</param>
/// <param name="AlbumCount">Number of distinct albums of these tracks.</param>
/// <param name="ArtistCount">Number of artists that move to the kept genre.</param>
/// <param name="SmartPlaylistCount">Number of smart playlists whose criteria name one of the two genres.</param>
/// <param name="Blockers">Reasons the merge cannot start. Empty when it can.</param>
public sealed record GenreMergePreview(
    long SourceId,
    string SourceName,
    long TargetId,
    string TargetName,
    int FileCount,
    int TrackCount,
    int AlbumCount,
    int ArtistCount,
    int SmartPlaylistCount,
    IReadOnlyList<ArtistRenameBlocker> Blockers);