namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RelocateAlbumFolderRequestValidator : Validator<RelocateAlbumFolderRequest>
{
    public RelocateAlbumFolderRequestValidator()
    {
        Rule(x => x.AlbumId).GreaterThan(0L);
        Rule(x => x.Folder).Required();
    }
}