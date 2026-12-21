namespace Rok.Application.Features.Genres.Requests;

public sealed class ResumeGenreTagWriteRequestValidator : Validator<ResumeGenreTagWriteRequest>
{
    public ResumeGenreTagWriteRequestValidator()
    {
        Rule(x => x.GenreId).GreaterThan(0L);
    }
}