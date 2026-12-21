using Rok.Application.Features.Genres.Rename;

namespace Rok.Application.Interfaces.Repositories;

public interface IGenreRenameRepository
{
    /// <summary>
    /// In one transaction: sets the genre name, stores the rewritten smart playlist criteria and the pending tag writes.
    /// The counters do not change. Everything is rolled back on failure.
    /// </summary>
    Task ApplyAsync(GenreRenameDbChange change, CancellationToken cancellationToken = default);
}