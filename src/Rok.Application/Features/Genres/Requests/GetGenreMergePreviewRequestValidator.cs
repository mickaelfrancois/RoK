namespace Rok.Application.Features.Genres.Requests;

public sealed class GetGenreMergePreviewRequestValidator : Validator<GetGenreMergePreviewRequest>
{
    public GetGenreMergePreviewRequestValidator()
    {
        Rule(x => x.SourceId).GreaterThan(0L);
        Rule(x => x.TargetId).GreaterThan(0L);
        Rule(x => x.IsSelfMerge).Must(isSelf => !isSelf).Message("A genre cannot be merged with itself.");
    }
}