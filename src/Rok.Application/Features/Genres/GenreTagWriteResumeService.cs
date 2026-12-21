using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Genres;

/// <summary>
/// Writes again, from the database values, the files of the albums of a genre that an earlier rename or merge left half done.
/// The write gate is not held here: each album resume takes it itself.
/// Tracks without album are not reached by the album resume: their pending row stays, and a rescan still reads the database value.
/// The outcome reuses <see cref="AlbumTagWriteOutcome"/> with <see cref="AlbumTagWriteOutcome.AlbumId"/> set to 0.
/// </summary>
public class GenreTagWriteResumeService(
    IPendingTagWriteRepository pendingTagWriteRepository,
    AlbumEditService albumEditService,
    IAppOptions appOptions)
{
    private const long NoAlbum = 0;

    /// <summary>
    /// Resumes the pending writes of every album that holds a track of the genre.
    /// </summary>
    /// <param name="genreId">Id of the genre.</param>
    /// <param name="progress">Receives the progress of the file writing, album by album.</param>
    /// <param name="cancellationToken">Token observed between two files.</param>
    /// <returns>The outcome with the worst state of the albums, or the first error met.</returns>
    public async Task<Result<AlbumTagWriteOutcome>> ResumeAsync(long genreId, IProgress<ArtistRenameProgress>? progress, CancellationToken cancellationToken)
    {
        if (!appOptions.WriteTagsEnabled)
            return Result<AlbumTagWriteOutcome>.Fail(new OperationError("genre.resume.disabled", "Writing tags is turned off."));

        await pendingTagWriteRepository.DeleteOrphansAsync(cancellationToken);

        IReadOnlyList<long> albumIds = await pendingTagWriteRepository.GetAlbumIdsByGenreAsync(genreId, cancellationToken);
        EArtistRenameState state = EArtistRenameState.Completed;
        List<ArtistRenameBlocker> blockers = [];
        List<ArtistRenameFailure> failures = [];
        List<long> artistIds = [];

        foreach (long albumId in albumIds)
        {
            Result<AlbumTagWriteOutcome> result = await albumEditService.ResumeAsync(albumId, progress, cancellationToken);

            if (result.IsFailure)
                return result;

            AlbumTagWriteOutcome outcome = result.Value;

            state = Worst(state, outcome.State);
            blockers.AddRange(outcome.Blockers);
            failures.AddRange(outcome.Failures);
            artistIds.AddRange(outcome.UpdatedArtistIds);
        }

        return Result<AlbumTagWriteOutcome>.Ok(new AlbumTagWriteOutcome(state, NoAlbum, blockers, failures, artistIds.Distinct().ToList(), []));
    }

    private static EArtistRenameState Worst(EArtistRenameState left, EArtistRenameState right)
    {
        return Severity(right) > Severity(left) ? right : left;
    }

    private static int Severity(EArtistRenameState state)
    {
        return state switch
        {
            EArtistRenameState.Failed => 3,
            EArtistRenameState.Blocked => 2,
            EArtistRenameState.Partial => 1,
            _ => 0
        };
    }
}