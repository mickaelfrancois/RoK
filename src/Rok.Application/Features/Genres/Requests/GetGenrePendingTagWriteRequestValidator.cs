namespace Rok.Application.Features.Genres.Requests;

public sealed class GetGenrePendingTagWriteRequestValidator : Validator<GetGenrePendingTagWriteRequest>
{
    public GetGenrePendingTagWriteRequestValidator()
    {
        Rule(x => x.GenreId).GreaterThan(0L);
    }
}