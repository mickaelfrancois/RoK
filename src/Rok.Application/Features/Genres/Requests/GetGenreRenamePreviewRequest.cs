using Rok.Application.Features.Genres.Rename;

namespace Rok.Application.Features.Genres.Requests;

/// <summary>
/// Tells what renaming a genre would do, without changing anything.
/// </summary>
/// <param name="genreId">Id of the genre.</param>
/// <param name="newName">Name asked by the user.</param>
public class GetGenreRenamePreviewRequest(long genreId, string newName) : IRequest<Result<GenreRenamePreview>>
{
    public long GenreId { get; } = genreId;

    public string NewName { get; } = newName;
}