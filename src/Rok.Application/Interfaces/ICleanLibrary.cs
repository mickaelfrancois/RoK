namespace Rok.Application.Interfaces;

public interface ICleanLibrary
{
    /// <summary>
    /// Removes the tracks that were not read, then the albums, artists and genres left without tracks.
    /// </summary>
    /// <returns>The albums, artists and genres that lost tracks, whose statistics must be recomputed.</returns>
    Task<CleanLibraryResult> CleanAsync(IEnumerable<long> trackIDReaded, ImportStatisticsDto statistics, CancellationToken cancellationToken);
}