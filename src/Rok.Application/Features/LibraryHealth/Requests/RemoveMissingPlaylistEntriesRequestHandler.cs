using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RemoveMissingPlaylistEntriesRequestHandler(ILibraryRepairRepository repairRepository) : IRequestHandler<RemoveMissingPlaylistEntriesRequest, Result<int>>
{
    public async Task<Result<int>> Handle(RemoveMissingPlaylistEntriesRequest request, CancellationToken cancellationToken)
    {
        int removed = await repairRepository.RemoveMissingPlaylistEntriesAsync([.. request.PlaylistIds.Distinct()], cancellationToken);

        return Result<int>.Ok(removed);
    }
}