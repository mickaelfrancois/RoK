using Rok.Application.Features.Artists.Rename;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Genres.Merge;

/// <summary>
/// Everything the database must record when a genre is merged into another one, applied in one transaction.
/// </summary>
/// <param name="SourceId">Id of the genre that disappears.</param>
/// <param name="TargetId">Id of the genre that stays.</param>
/// <param name="Criteria">Rewritten smart playlist criteria; only the playlists that changed.</param>
/// <param name="PendingWrites">Files whose genre tag is still to write.</param>
public sealed record GenreMergeDbChange(
    long SourceId,
    long TargetId,
    IReadOnlyList<PlaylistCriteriaChange> Criteria,
    IReadOnlyList<PendingTagWrite> PendingWrites);