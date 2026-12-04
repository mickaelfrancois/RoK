namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Validates <see cref="GetArtistOfficialNameRequest"/>.
/// </summary>
public sealed class GetArtistOfficialNameRequestValidator : Validator<GetArtistOfficialNameRequest>
{
    /// <summary>
    /// Requires a MusicBrainz id.
    /// </summary>
    public GetArtistOfficialNameRequestValidator()
    {
        Rule(x => x.MusicBrainzId).Required();
    }
}