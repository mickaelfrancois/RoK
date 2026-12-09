using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class PreviewAlbumReplacementRequestHandler(AlbumReplacementService service) : IRequestHandler<PreviewAlbumReplacementRequest, Result<AlbumReplacementPreview>>
{
    public Task<Result<AlbumReplacementPreview>> Handle(PreviewAlbumReplacementRequest request, CancellationToken cancellationToken)
    {
        return service.PreviewAsync(request.AlbumId, request.RipFolder, request.ForcedPairings, request.ReplaceWholeAlbum, request.CachedRips, cancellationToken);
    }
}