namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class PreviewAlbumReplacementRequestValidator : Validator<PreviewAlbumReplacementRequest>
{
    public PreviewAlbumReplacementRequestValidator()
    {
        Rule(x => x.AlbumId).GreaterThan(0L);
        Rule(x => x.RipFolder).Must(folder => !string.IsNullOrWhiteSpace(folder)).Message("The rip folder must not be blank.");
    }
}