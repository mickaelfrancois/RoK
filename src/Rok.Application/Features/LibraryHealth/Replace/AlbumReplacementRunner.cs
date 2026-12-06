using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>
/// Applies a replacement plan. Order: prepare and place the new files, record the database, then finish the files.
/// A failure before the database commit puts every file back; after the commit only warnings remain.
/// </summary>
/// <remarks>
/// The database is shared on one connection owned by the caller's context: <see cref="IAlbumReplacementRepository.RecordAsync"/>
/// must run there. Do not add <c>ConfigureAwait(false)</c> before that call; the executor does its own file work off thread.
/// </remarks>
public sealed class AlbumReplacementRunner(IAlbumReplacementExecutor executor, IAlbumReplacementRepository repository)
{
    /// <summary>Applies <paramref name="plan"/>.</summary>
    /// <param name="plan">A plan without blockers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<ReplaceAlbumResult> ApplyAsync(ReplaceAlbumPlan plan, CancellationToken cancellationToken = default)
    {
        if (!plan.CanApply)
            return new ReplaceAlbumResult(false, [], "the plan has blockers");

        ReplacementPlacement placement = new();

        try
        {
            await executor.PrepareAndPlaceAsync(plan, placement, cancellationToken);
            await repository.RecordAsync(plan, cancellationToken);
        }
        catch (Exception ex)
        {
            IReadOnlyList<string> rollbackErrors = await executor.RollbackAsync(placement, CancellationToken.None);
            string error = ex.Message + (rollbackErrors.Count > 0 ? $" — ROLLBACK INCOMPLETE: {string.Join("; ", rollbackErrors)}" : string.Empty);

            return new ReplaceAlbumResult(false, [], error);
        }

        try
        {
            IReadOnlyList<string> warnings = await executor.FinishAsync(plan, placement, cancellationToken);

            return new ReplaceAlbumResult(true, warnings, null);
        }
        catch (Exception ex)
        {
            return new ReplaceAlbumResult(true, [$"Finishing the files failed after the database was updated: {ex.Message}"], null);
        }
    }
}