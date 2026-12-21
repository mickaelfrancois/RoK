using Rok.Application.Features.Genres.Rename;

namespace Rok.Application.Features.Genres.Requests;

public sealed class GetGenreRenamePreviewRequestValidator : Validator<GetGenreRenamePreviewRequest>
{
    public GetGenreRenamePreviewRequestValidator()
    {
        Rule(x => x.GenreId).GreaterThan(0L);
        Rule(x => x.NewName).Must(name => !string.IsNullOrWhiteSpace(name)).Message("The genre name must not be blank.");
        Rule(x => x.NewName).Must(name => name is null || name.Length <= GenreRenameLimits.MaxNameLength).Message($"The genre name must not exceed {GenreRenameLimits.MaxNameLength} characters.");
    }
}