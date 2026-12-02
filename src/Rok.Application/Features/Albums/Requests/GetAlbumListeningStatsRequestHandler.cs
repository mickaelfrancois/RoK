using Rok.Application.Features.ListeningEvents;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Albums.Requests;

public class GetAlbumListeningStatsRequest(long albumId) : IRequest<Result<ListeningStatsDto>>
{
    public long AlbumId { get; } = albumId;
}

public sealed class GetAlbumListeningStatsRequestValidator : Validator<GetAlbumListeningStatsRequest>
{
    public GetAlbumListeningStatsRequestValidator()
    {
        Rule(x => x.AlbumId).GreaterThan(0L);
    }
}


public class GetAlbumListeningStatsRequestHandler(IListeningEventRepository listeningEventRepository) : IRequestHandler<GetAlbumListeningStatsRequest, Result<ListeningStatsDto>>
{
    public async Task<Result<ListeningStatsDto>> Handle(GetAlbumListeningStatsRequest request, CancellationToken cancellationToken)
    {
        ListeningStatsDto stats = await listeningEventRepository.GetAlbumListeningStatsAsync(request.AlbumId);

        return Result<ListeningStatsDto>.Ok(stats);
    }
}