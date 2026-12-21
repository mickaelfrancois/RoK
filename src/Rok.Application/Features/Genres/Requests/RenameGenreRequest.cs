using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;

namespace Rok.Application.Features.Genres.Requests;

/// <summary>
/// Renames a genre in the database and in the tags of its files. The genre keeps its id.
/// </summary>
/// <param name="genreId">Id of the genre.</param>
/// <param name="newName">Name asked by the user.</param>
public class RenameGenreRequest(long genreId, string newName) : IRequest<Result<GenreRenameOutcome>>
{
    public long GenreId { get; } = genreId;

    public string NewName { get; } = newName;

    /// <summary>
    /// Receives the progress of the file writing.
    /// </summary>
    public IProgress<ArtistRenameProgress>? Progress { get; init; }
}