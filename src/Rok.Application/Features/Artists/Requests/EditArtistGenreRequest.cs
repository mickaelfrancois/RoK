using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Changes the genre of an artist in the database and in the tags of the files of its tracks that carry the old genre.
/// The outcome is an <see cref="AlbumTagWriteOutcome"/> whose <see cref="AlbumTagWriteOutcome.AlbumId"/> is 0: no single album is involved.
/// </summary>
/// <param name="artistId">Id of the artist.</param>
/// <param name="genreName">Genre name asked by the user.</param>
public class EditArtistGenreRequest(long artistId, string genreName) : IRequest<Result<AlbumTagWriteOutcome>>
{
    public long ArtistId { get; } = artistId;

    public string GenreName { get; } = genreName;

    /// <summary>
    /// Receives the progress of the file writing.
    /// </summary>
    public IProgress<ArtistRenameProgress>? Progress { get; init; }
}