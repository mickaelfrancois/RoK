namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Tells whether some files of an artist still wait for a tag write left half done by an earlier genre change.
/// </summary>
/// <param name="artistId">Id of the artist.</param>
public class GetArtistPendingTagWriteRequest(long artistId) : IRequest<Result<bool>>
{
    public long ArtistId { get; } = artistId;
}