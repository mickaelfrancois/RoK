namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Gets the official name of an artist from the music data API, by its MusicBrainz id.
/// Fails with a <see cref="NotFoundError"/> when the API does not know the id,
/// and with an <see cref="OperationError"/> when the API cannot answer (turned off, offline, timeout, rate limit).
/// </summary>
/// <param name="musicBrainzId">MusicBrainz id of the artist.</param>
public class GetArtistOfficialNameRequest(string musicBrainzId) : IRequest<Result<string>>
{
    /// <summary>
    /// MusicBrainz id of the artist.
    /// </summary>
    public string MusicBrainzId { get; } = musicBrainzId;
}