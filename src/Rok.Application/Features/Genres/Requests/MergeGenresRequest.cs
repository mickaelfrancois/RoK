using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;

namespace Rok.Application.Features.Genres.Requests;

/// <summary>
/// Merges a genre into another one, in the database and in the tags of its files. The source genre disappears.
/// </summary>
/// <param name="sourceId">Id of the genre that disappears.</param>
/// <param name="targetId">Id of the genre that stays.</param>
public class MergeGenresRequest(long sourceId, long targetId) : IRequest<Result<GenreMergeOutcome>>
{
    public long SourceId { get; } = sourceId;

    public long TargetId { get; } = targetId;

    /// <summary>
    /// True when both ids designate the same genre, which no merge accepts.
    /// </summary>
    public bool IsSelfMerge => SourceId == TargetId;

    /// <summary>
    /// Receives the progress of the file writing.
    /// </summary>
    public IProgress<ArtistRenameProgress>? Progress { get; init; }
}