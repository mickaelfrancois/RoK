using Rok.Application.Features.Genres.Merge;

namespace Rok.Application.Features.Genres.Requests;

/// <summary>
/// Tells what merging a genre into another one would do, without changing anything.
/// </summary>
/// <param name="sourceId">Id of the genre that disappears.</param>
/// <param name="targetId">Id of the genre that stays.</param>
public class GetGenreMergePreviewRequest(long sourceId, long targetId) : IRequest<Result<GenreMergePreview>>
{
    public long SourceId { get; } = sourceId;

    public long TargetId { get; } = targetId;

    /// <summary>
    /// True when both ids designate the same genre, which no merge accepts.
    /// </summary>
    public bool IsSelfMerge => SourceId == TargetId;
}