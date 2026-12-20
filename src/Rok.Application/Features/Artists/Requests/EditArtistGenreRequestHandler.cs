using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Genre;

namespace Rok.Application.Features.Artists.Requests;

public class EditArtistGenreRequestHandler(ArtistGenreEditService artistGenreEditService) : IRequestHandler<EditArtistGenreRequest, Result<AlbumTagWriteOutcome>>
{
    public Task<Result<AlbumTagWriteOutcome>> Handle(EditArtistGenreRequest request, CancellationToken cancellationToken)
    {
        return artistGenreEditService.EditAsync(request.ArtistId, request.GenreName, request.Progress, cancellationToken);
    }
}