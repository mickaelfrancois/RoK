namespace Rok.Application.Features.Artists.Requests;

public sealed class ResumeArtistTagWriteRequestValidator : Validator<ResumeArtistTagWriteRequest>
{
    public ResumeArtistTagWriteRequestValidator()
    {
        Rule(x => x.ArtistId).GreaterThan(0L);
    }
}