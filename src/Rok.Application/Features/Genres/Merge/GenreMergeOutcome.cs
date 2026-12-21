using Rok.Application.Features.Albums.Edit;

namespace Rok.Application.Features.Genres.Merge;

/// <summary>
/// Result of a genre merge.
/// </summary>
/// <param name="Write">State, blockers and failures of the merge. Its album id is 0.</param>
/// <param name="TargetId">Id of the kept genre.</param>
/// <param name="ChangedPlaylistIds">Smart playlists whose criteria were rewritten.</param>
public sealed record GenreMergeOutcome(AlbumTagWriteOutcome Write, long TargetId, IReadOnlyList<long> ChangedPlaylistIds);