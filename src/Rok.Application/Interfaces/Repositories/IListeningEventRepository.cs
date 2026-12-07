using Rok.Application.Features.Insights;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Recap;

namespace Rok.Application.Interfaces.Repositories;

public interface IListeningEventRepository : IRepository<ListeningEventEntity>
{
    Task<InsightsDto> GetInsightsAsync(DateTime month);

    Task<ListeningStatsDto> GetAlbumListeningStatsAsync(long albumId);

    Task<ListeningStatsDto> GetArtistListeningStatsAsync(long artistId);

    /// <summary>
    /// Counts the listens that were not skipped in <c>[startUtc, endUtc)</c>.
    /// </summary>
    Task<int> CountListensAsync(DateTime startUtc, DateTime endUtc);

    /// <summary>
    /// Reads the raw inputs of a year recap for <c>[startUtc, endUtc)</c>. Dates in the result are local; the previous snapshots are left empty for the caller to fill.
    /// </summary>
    Task<YearRecapSource> GetYearRecapSourceAsync(DateTime startUtc, DateTime endUtc);
}