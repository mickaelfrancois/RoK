namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class DeleteAlbumFilesRequestValidator : Validator<DeleteAlbumFilesRequest>
{
    public DeleteAlbumFilesRequestValidator()
    {
        Rule(x => x.AlbumId).GreaterThan(0L);
        Rule(x => x.ConfirmedTargets).Must(targets => targets is { Count: > 0 }).Message("At least one target must be confirmed.");
    }
}