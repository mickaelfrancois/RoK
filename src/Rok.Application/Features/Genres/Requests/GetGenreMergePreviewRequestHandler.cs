using Rok.Application.Features.Genres.Merge;

namespace Rok.Application.Features.Genres.Requests;

public class GetGenreMergePreviewRequestHandler(GenreMergeService genreMergeService) : IRequestHandler<GetGenreMergePreviewRequest, Result<GenreMergePreview>>
{
    public Task<Result<GenreMergePreview>> Handle(GetGenreMergePreviewRequest request, CancellationToken cancellationToken)
    {
        return genreMergeService.PreviewAsync(request.SourceId, request.TargetId, cancellationToken);
    }
}