using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Genre;

namespace Rok.Application.Features.Artists.Requests;

public class ResumeArtistTagWriteRequestHandler(ArtistGenreEditService artistGenreEditService) : IRequestHandler<ResumeArtistTagWriteRequest, Result<AlbumTagWriteOutcome>>
{
    public Task<Result<AlbumTagWriteOutcome>> Handle(ResumeArtistTagWriteRequest request, CancellationToken cancellationToken)
    {
        return artistGenreEditService.ResumeAsync(request.ArtistId, request.Progress, cancellationToken);
    }
}