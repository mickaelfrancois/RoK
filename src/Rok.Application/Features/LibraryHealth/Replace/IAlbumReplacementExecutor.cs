namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>
/// The file side of the replacement of an album. Every method does its file work off the calling thread and touches no database:
/// <see cref="AlbumReplacementRunner"/> calls the repository between the phases, on the caller's context.
/// </summary>
public interface IAlbumReplacementExecutor
{
    /// <summary>
    /// Copies each new file under a temporary name, fixes and verifies its tags, moves the old files aside, then gives the new files
    /// their final name. Records every step in <paramref name="placement"/>. Throws on failure; the caller then rolls back.
    /// </summary>
    Task PrepareAndPlaceAsync(ReplaceAlbumPlan plan, ReplacementPlacement placement, CancellationToken cancellationToken = default);

    /// <summary>Puts every file back in place. Returns the problems met, empty when the rollback is complete.</summary>
    Task<IReadOnlyList<string>> RollbackAsync(ReplacementPlacement placement, CancellationToken cancellationToken = default);

    /// <summary>
    /// After the database commit: file dates, lyrics, album tag of the kept files, Recycle Bin for the old files.
    /// Returns warnings only, never throws for a file problem.
    /// </summary>
    Task<IReadOnlyList<string>> FinishAsync(ReplaceAlbumPlan plan, ReplacementPlacement placement, CancellationToken cancellationToken = default);
}