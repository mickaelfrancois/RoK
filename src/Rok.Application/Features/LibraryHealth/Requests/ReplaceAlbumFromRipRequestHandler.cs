using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class ReplaceAlbumFromRipRequestHandler(AlbumReplacementService service) : IRequestHandler<ReplaceAlbumFromRipRequest, Result<AlbumReplacementOutcome>>
{
    public Task<Result<AlbumReplacementOutcome>> Handle(ReplaceAlbumFromRipRequest request, CancellationToken cancellationToken)
    {
        return service.ApplyAsync(request.AlbumId, request.RipFolder, request.ForcedPairings, request.ReplaceWholeAlbum, request.AlbumName, request.CopyCover, request.ConfirmedKey, cancellationToken);
    }
}