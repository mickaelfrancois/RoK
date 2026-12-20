using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Artists.Requests;

/// <summary>
/// Writes again, from the database values, the files of an artist that an earlier genre change left half done.
/// The outcome is an <see cref="AlbumTagWriteOutcome"/> whose <see cref="AlbumTagWriteOutcome.AlbumId"/> is 0: no single album is involved.
/// </summary>
/// <param name="artistId">Id of the artist.</param>
public class ResumeArtistTagWriteRequest(long artistId) : IRequest<Result<AlbumTagWriteOutcome>>
{
    public long ArtistId { get; } = artistId;

    /// <summary>
    /// Receives the progress of the file writing.
    /// </summary>
    public IProgress<ArtistRenameProgress>? Progress { get; init; }
}