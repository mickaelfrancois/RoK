namespace Rok.Application.Interfaces.Repositories;

/// <summary>Recomputes the stored counters of the library (track counts, durations, album counts, year range).</summary>
public interface ILibraryCounterRepository
{
    /// <summary>Recomputes the counters of every album, artist and genre from the tracks and albums, in one transaction.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of albums, artists and genres whose counters were wrong and have been corrected.</returns>
    Task<int> RecountAllAsync(CancellationToken cancellationToken = default);
}