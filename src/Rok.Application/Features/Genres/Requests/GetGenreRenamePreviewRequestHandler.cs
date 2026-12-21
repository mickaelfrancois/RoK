using Rok.Application.Features.Genres.Rename;

namespace Rok.Application.Features.Genres.Requests;

public class GetGenreRenamePreviewRequestHandler(GenreRenameService genreRenameService) : IRequestHandler<GetGenreRenamePreviewRequest, Result<GenreRenamePreview>>
{
    public Task<Result<GenreRenamePreview>> Handle(GetGenreRenamePreviewRequest request, CancellationToken cancellationToken)
    {
        return genreRenameService.PreviewAsync(request.GenreId, request.NewName, cancellationToken);
    }
}