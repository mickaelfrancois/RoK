using Rok.Application.Features.Albums.Edit;

namespace Rok.Application.Features.Genres.Rename;

/// <summary>
/// Result of a genre rename.
/// </summary>
/// <param name="Write">State, blockers and failures of the rename. Its album id is 0.</param>
/// <param name="ChangedPlaylistIds">Smart playlists whose criteria were rewritten.</param>
public sealed record GenreRenameOutcome(AlbumTagWriteOutcome Write, IReadOnlyList<long> ChangedPlaylistIds);