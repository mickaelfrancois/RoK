using Rok.Application.Features.Artists.Genre;

namespace Rok.Application.Features.Artists.Requests;

public class GetArtistGenreEditPreviewRequestHandler(ArtistGenreEditService artistGenreEditService) : IRequestHandler<GetArtistGenreEditPreviewRequest, Result<ArtistGenreEditPreview>>
{
    public Task<Result<ArtistGenreEditPreview>> Handle(GetArtistGenreEditPreviewRequest request, CancellationToken cancellationToken)
    {
        return artistGenreEditService.PreviewAsync(request.ArtistId, request.GenreName, cancellationToken);
    }
}