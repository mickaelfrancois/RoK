using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tags;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Genres;

/// <summary>
/// Writes again, from the database values, the files of the tracks of a genre that an earlier rename or merge left half done.
/// The tracks without album are included, and the write gate is held for the whole resume.
/// The outcome reuses <see cref="AlbumTagWriteOutcome"/> with <see cref="AlbumTagWriteOutcome.AlbumId"/> set to 0.
/// </summary>
public class GenreTagWriteResumeService(
    IPendingTagWriteRepository pendingTagWriteRepository,
    ITrackRepository trackRepository,
    PendingTagWriteResumer pendingTagWriteResumer,
    IImport import,
    ILibraryWriteGate libraryWriteGate,
    IAppOptions appOptions)
{
    private const long NoAlbum = 0;

    /// <summary>
    /// Resumes the pending writes of every track of the genre, tracks without album included.
    /// </summary>
    /// <param name="genreId">Id of the genre.</param>
    /// <param name="progress">Receives the progress of the file writing, group by group.</param>
    /// <param name="cancellationToken">Token observed between two files.</param>
    /// <returns>The outcome with the worst state of the groups, or an error when writing tags is turned off.</returns>
    public async Task<Result<AlbumTagWriteOutcome>> ResumeAsync(long genreId, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        if (!appOptions.WriteTagsEnabled)
            return Result<AlbumTagWriteOutcome>.Fail(new OperationError("genre.resume.disabled", "Writing tags is turned off."));

        if (await pendingTagWriteRepository.CountByGenreAsync([genreId], cancellationToken) == 0)
            return Result<AlbumTagWriteOutcome>.Ok(new AlbumTagWriteOutcome(EArtistRenameState.Completed, NoAlbum, [], [], [], []));

        IDisposable? lease = null;

        try
        {
            if (import.UpdateInProgress || !libraryWriteGate.TryEnter(out lease))
                return Result<AlbumTagWriteOutcome>.Ok(Busy());

            await pendingTagWriteRepository.DeleteOrphansAsync(cancellationToken);

            IReadOnlyList<PendingTagWrite> pending = await pendingTagWriteRepository.GetByGenreAsync(genreId, cancellationToken);
            IEnumerable<TrackEntity> tracks = await trackRepository.GetByGenreIdAsync(genreId);
            AlbumTagWriteOutcome outcome = await pendingTagWriteResumer.ResumeAsync(tracks, pending, progress, cancellationToken);

            return Result<AlbumTagWriteOutcome>.Ok(outcome with { AlbumId = NoAlbum });
        }
        finally
        {
            lease?.Dispose();
        }
    }

    private static AlbumTagWriteOutcome Busy()
    {
        ArtistRenameBlocker busy = new(string.Empty, EArtistRenameBlock.ImportInProgress, null);

        return new AlbumTagWriteOutcome(EArtistRenameState.Blocked, NoAlbum, [busy], [], [], []);
    }
}