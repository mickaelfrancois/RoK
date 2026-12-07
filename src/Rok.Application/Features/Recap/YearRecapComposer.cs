using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Recap;

/// <summary>
/// Assembles the recap of a year: reads the raw source, adds the frozen snapshots of the previous years and runs
/// <see cref="YearRecapBuilder"/>. It is the only place that turns the repositories into a <see cref="YearRecapDto"/>.
/// </summary>
public sealed class YearRecapComposer(IListeningEventRepository listeningEvents, IYearRecapRepository recaps, TimeProvider timeProvider)
{
    /// <summary>The period of the recap of <paramref name="year"/> right now, or null when the year has none.</summary>
    public RecapPeriod? GetPeriod(int year)
        => RecapCalendar.GetPeriod(year, timeProvider.GetUtcNow(), timeProvider.LocalTimeZone);

    /// <summary>The period of the December preview of the running year, or null outside December.</summary>
    public RecapPeriod? GetPreviewPeriod()
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        int year = TimeZoneInfo.ConvertTime(now, timeProvider.LocalTimeZone).Year;
        RecapPeriod? period = RecapCalendar.GetPeriod(year, now, timeProvider.LocalTimeZone);

        return period is { IsFinal: false } ? period : null;
    }

    /// <summary>The past years that still need a final snapshot.</summary>
    public IReadOnlyList<int> GetYearsToFreeze(IReadOnlyCollection<int> frozenYears)
        => RecapCalendar.YearsToFreeze(timeProvider.GetUtcNow(), timeProvider.LocalTimeZone, frozenYears);

    /// <summary>True when the period holds enough counted listens for a recap. A single cheap <c>COUNT</c>.</summary>
    public async Task<bool> HasEnoughListensAsync(RecapPeriod period)
        => await listeningEvents.CountListensAsync(period.StartUtc, period.EndUtc) >= RecapCalendar.MinimumListens;

    /// <summary>Runs the full computation of a period: the reads and the builder.</summary>
    public async Task<YearRecapDto> ComposeAsync(int year, RecapPeriod period, CancellationToken cancellationToken = default)
    {
        YearRecapSource source = await listeningEvents.GetYearRecapSourceAsync(period.StartUtc, period.EndUtc);
        IReadOnlyList<int> frozenYears = await recaps.GetFrozenYearsAsync(cancellationToken);

        YearRecapDto? previous = frozenYears.Contains(year - 1) ? await recaps.GetAsync(year - 1, cancellationToken) : null;
        List<YearRecapDto> older = [];

        foreach (int frozenYear in frozenYears.Where(y => y < year - 1))
        {
            YearRecapDto? snapshot = await recaps.GetAsync(frozenYear, cancellationToken);
            if (snapshot is not null) older.Add(snapshot);
        }

        YearRecapSource full = source with { PreviousSnapshot = previous, OlderSnapshots = older };

        return YearRecapBuilder.Build(full, year, period.StartLocal, period.EndLocal, period.IsFinal);
    }
}