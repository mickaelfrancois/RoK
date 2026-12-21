namespace Rok.Application.Features.Genres.Requests;

/// <summary>
/// Tells whether some files of a genre still wait for a tag write left half done by an earlier rename or merge.
/// </summary>
/// <param name="genreId">Id of the genre.</param>
public class GetGenrePendingTagWriteRequest(long genreId) : IRequest<Result<bool>>
{
    public long GenreId { get; } = genreId;
}