namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RecountAlbumTracksRequestValidator : Validator<RecountAlbumTracksRequest>
{
    public RecountAlbumTracksRequestValidator()
    {
        Rule(x => x.AlbumIds).Must(ids => ids is { Count: > 0 } && ids.All(id => id > 0)).Message("At least one album is required and every id must be positive.");
    }
}