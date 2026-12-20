using Rok.Application.Features.Artists.Genre;

namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Tells what changing the genre of an artist would do, without changing anything.
/// </summary>
/// <param name="artistId">Id of the artist.</param>
/// <param name="genreName">Genre name asked by the user.</param>
public class GetArtistGenreEditPreviewRequest(long artistId, string genreName) : IRequest<Result<ArtistGenreEditPreview>>
{
    public long ArtistId { get; } = artistId;

    public string GenreName { get; } = genreName;
}