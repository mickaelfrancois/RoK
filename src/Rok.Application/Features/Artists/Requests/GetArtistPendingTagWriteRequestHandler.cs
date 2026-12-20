using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Artists.Requests;

public class GetArtistPendingTagWriteRequestHandler(IPendingTagWriteRepository pendingTagWriteRepository) : IRequestHandler<GetArtistPendingTagWriteRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(GetArtistPendingTagWriteRequest request, CancellationToken cancellationToken)
    {
        int count = await pendingTagWriteRepository.CountByArtistAsync(request.ArtistId, cancellationToken);

        return Result<bool>.Ok(count > 0);
    }
}