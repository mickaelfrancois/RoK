namespace Rok.Application.Features.Artists.Requests;

public sealed class GetArtistPendingTagWriteRequestValidator : Validator<GetArtistPendingTagWriteRequest>
{
    public GetArtistPendingTagWriteRequestValidator()
    {
        Rule(x => x.ArtistId).GreaterThan(0L);
    }
}