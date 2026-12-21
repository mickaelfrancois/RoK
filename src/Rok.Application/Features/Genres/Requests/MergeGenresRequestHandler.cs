using Rok.Application.Features.Genres.Merge;

namespace Rok.Application.Features.Genres.Requests;

public class MergeGenresRequestHandler(GenreMergeService genreMergeService) : IRequestHandler<MergeGenresRequest, Result<GenreMergeOutcome>>
{
    public Task<Result<GenreMergeOutcome>> Handle(MergeGenresRequest request, CancellationToken cancellationToken)
    {
        return genreMergeService.MergeAsync(request.SourceId, request.TargetId, request.Progress, cancellationToken);
    }
}