using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Genres.Requests;

public class GetGenrePendingTagWriteRequestHandler(IPendingTagWriteRepository pendingTagWriteRepository) : IRequestHandler<GetGenrePendingTagWriteRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(GetGenrePendingTagWriteRequest request, CancellationToken cancellationToken)
    {
        int count = await pendingTagWriteRepository.CountByGenreAsync([request.GenreId], cancellationToken);

        return Result<bool>.Ok(count > 0);
    }
}