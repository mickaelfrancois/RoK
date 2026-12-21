using Rok.Application.Features.Albums.Edit;

namespace Rok.Application.Features.Genres.Requests;

public class ResumeGenreTagWriteRequestHandler(GenreTagWriteResumeService genreTagWriteResumeService) : IRequestHandler<ResumeGenreTagWriteRequest, Result<AlbumTagWriteOutcome>>
{
    public Task<Result<AlbumTagWriteOutcome>> Handle(ResumeGenreTagWriteRequest request, CancellationToken cancellationToken)
    {
        return genreTagWriteResumeService.ResumeAsync(request.GenreId, request.Progress, cancellationToken);
    }
}