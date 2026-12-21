using Rok.Application.Features.Artists.Rename;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Genres.Rename;

/// <summary>
/// Everything the database must record when a genre is renamed, applied in one transaction.
/// </summary>
/// <param name="GenreId">Id of the renamed genre; it never changes.</param>
/// <param name="NewName">Name after the rename.</param>
/// <param name="Criteria">Rewritten smart playlist criteria; only the playlists that changed.</param>
/// <param name="PendingWrites">Files whose genre tag is still to write.</param>
public sealed record GenreRenameDbChange(
    long GenreId,
    string NewName,
    IReadOnlyList<PlaylistCriteriaChange> Criteria,
    IReadOnlyList<PendingTagWrite> PendingWrites);