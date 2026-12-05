namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class GetAlbumDeletionPreviewRequestValidator : Validator<GetAlbumDeletionPreviewRequest>
{
    public GetAlbumDeletionPreviewRequestValidator()
    {
        Rule(x => x.AlbumId).GreaterThan(0L);
    }
}