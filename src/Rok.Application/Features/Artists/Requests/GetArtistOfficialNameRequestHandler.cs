using Microsoft.Extensions.Logging;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Interfaces;

namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Gets the official name of an artist from the music data API, queried by MusicBrainz id.
/// Never throws: an unknown id gives a <see cref="NotFoundError"/>, an API that cannot answer gives an <see cref="OperationError"/>.
/// </summary>
public class GetArtistOfficialNameRequestHandler(IMusicDataApiService musicDataApiService, ILogger<GetArtistOfficialNameRequestHandler> logger) : IRequestHandler<GetArtistOfficialNameRequest, Result<string>>
{
    /// <summary>
    /// Error code returned when the API cannot answer.
    /// </summary>
    public const string UnavailableCode = "artist.official_name.unavailable";

    /// <inheritdoc />
    public async Task<Result<string>> Handle(GetArtistOfficialNameRequest request, CancellationToken cancellationToken)
    {
        string musicBrainzId = request.MusicBrainzId.Trim();
        MusicDataArtistDto? artist;
        bool isDefinitive;

        try
        {
            // The API service caches artists by the name it is given: the id is passed as the name so the cache entry is keyed by the id.
            (artist, isDefinitive) = await musicDataApiService.GetArtistAsync(musicBrainzId, musicBrainzId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not get the official name of the artist with MusicBrainz id {MusicBrainzId}.", musicBrainzId);

            return Result<string>.Fail(Unavailable());
        }

        if (!isDefinitive)
            return Result<string>.Fail(Unavailable());

        if (artist is null || string.IsNullOrWhiteSpace(artist.Name))
            return Result<string>.Fail(NotFoundError.ForEntity("Artist", musicBrainzId));

        return Result<string>.Ok(artist.Name.Trim());
    }

    private static OperationError Unavailable()
    {
        return new OperationError(UnavailableCode, "The music data API cannot answer.");
    }
}