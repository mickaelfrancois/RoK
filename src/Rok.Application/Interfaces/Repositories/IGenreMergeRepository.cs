using Rok.Application.Features.Genres.Merge;

namespace Rok.Application.Interfaces.Repositories;

public interface IGenreMergeRepository
{
    /// <summary>
    /// In one transaction: folds the favorite flag and the listening data of the source genre into the target, moves tracks,
    /// albums, artists, listening history and the equalizer preset to it, stores the rewritten smart playlist criteria and the
    /// pending tag writes, recomputes the counters of the target and deletes the source genre last.
    /// Everything is rolled back on failure.
    /// </summary>
    Task ApplyAsync(GenreMergeDbChange change, CancellationToken cancellationToken = default);
}