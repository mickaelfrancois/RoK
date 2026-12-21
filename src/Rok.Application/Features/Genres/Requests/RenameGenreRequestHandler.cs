using Rok.Application.Features.Genres.Rename;

namespace Rok.Application.Features.Genres.Requests;

public class RenameGenreRequestHandler(GenreRenameService genreRenameService) : IRequestHandler<RenameGenreRequest, Result<GenreRenameOutcome>>
{
    public Task<Result<GenreRenameOutcome>> Handle(RenameGenreRequest request, CancellationToken cancellationToken)
    {
        return genreRenameService.RenameAsync(request.GenreId, request.NewName, request.Progress, cancellationToken);
    }
}