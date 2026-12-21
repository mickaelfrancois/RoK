using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Genres.Requests;

/// <summary>
/// Writes again, from the database values, the files of a genre that an earlier rename or merge left half done.
/// The outcome is an <see cref="AlbumTagWriteOutcome"/> whose <see cref="AlbumTagWriteOutcome.AlbumId"/> is 0: no single album is involved.
/// </summary>
/// <param name="genreId">Id of the genre.</param>
public class ResumeGenreTagWriteRequest(long genreId) : IRequest<Result<AlbumTagWriteOutcome>>
{
    public long GenreId { get; } = genreId;

    /// <summary>
    /// Receives the progress of the file writing.
    /// </summary>
    public IProgress<ArtistRenameProgress>? Progress { get; init; }
}