using Rok.Application.Features.Genres.Requests;

namespace Rok.ViewModels.Genre.Services;

public class GenreEditService(IMediator mediator)
{
    public async Task UpdateFavoriteAsync(GenreDto genre, bool isFavorite)
    {
        Result<bool> result = await mediator.Send(new UpdateGenreFavoriteRequest(genre.Id, isFavorite));

        if (result.IsFailure)
            return;

        genre.IsFavorite = isFavorite;
    }
}