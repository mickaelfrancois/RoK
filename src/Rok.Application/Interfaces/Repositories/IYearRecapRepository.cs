using Rok.Application.Features.Recap;

namespace Rok.Application.Interfaces.Repositories;

/// <summary>Stores the frozen yearly listening recaps. A frozen recap is never rewritten.</summary>
public interface IYearRecapRepository
{
    /// <summary>
    /// Gets the frozen recap of a year, or <see langword="null"/> when there is none or when the stored payload
    /// cannot be read (invalid JSON or a layout newer than this version). The caller treats both as "unavailable".
    /// </summary>
    Task<YearRecapDto?> GetAsync(int year, CancellationToken cancellationToken = default);

    /// <summary>Gets the years that have a frozen row, readable or not, in ascending order.</summary>
    Task<IReadOnlyList<int>> GetFrozenYearsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Freezes a recap. Returns <see langword="false"/> and keeps the existing row when the year is already frozen.
    /// </summary>
    Task<bool> TryInsertAsync(YearRecapDto recap, CancellationToken cancellationToken = default);
}