using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RecountAlbumTracksRequestHandler(ILibraryRepairRepository repairRepository) : IRequestHandler<RecountAlbumTracksRequest, Result<int>>
{
    public async Task<Result<int>> Handle(RecountAlbumTracksRequest request, CancellationToken cancellationToken)
    {
        int updated = await repairRepository.RecountAlbumsAsync([.. request.AlbumIds.Distinct()], cancellationToken);

        return Result<int>.Ok(updated);
    }
}