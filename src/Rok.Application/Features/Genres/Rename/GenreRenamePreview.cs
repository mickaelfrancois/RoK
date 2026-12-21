using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Genres.Rename;

/// <summary>
/// What a genre rename would do, shown before the user confirms.
/// </summary>
/// <param name="GenreId">Id of the genre; it never changes.</param>
/// <param name="OldName">Current name of the genre.</param>
/// <param name="NewName">Normalized name the genre will carry.</param>
/// <param name="FileCount">Number of files whose genre tag will be rewritten.</param>
/// <param name="AlbumCount">Number of distinct albums of these files.</param>
/// <param name="TrackCount">Number of tracks that carry the genre in the database.</param>
/// <param name="Blockers">Reasons the rename cannot start. Empty when it can.</param>
/// <param name="Collision">Another genre that already carries this name, null otherwise.</param>
public sealed record GenreRenamePreview(
    long GenreId,
    string OldName,
    string NewName,
    int FileCount,
    int AlbumCount,
    int TrackCount,
    IReadOnlyList<ArtistRenameBlocker> Blockers,
    GenreRenameCollision? Collision);