using Rok.Application.Features.Albums.Edit;

namespace Rok.Application.Features.Artists.Requests;

public sealed class GetArtistGenreEditPreviewRequestValidator : Validator<GetArtistGenreEditPreviewRequest>
{
    public GetArtistGenreEditPreviewRequestValidator()
    {
        Rule(x => x.ArtistId).GreaterThan(0L);
        Rule(x => x.GenreName).Must(genre => !string.IsNullOrWhiteSpace(genre)).Message("The genre name must not be blank.");
        Rule(x => x.GenreName).Must(genre => genre is null || genre.Length <= AlbumEditLimits.MaxNameLength).Message($"The genre name must not exceed {AlbumEditLimits.MaxNameLength} characters.");
    }
}