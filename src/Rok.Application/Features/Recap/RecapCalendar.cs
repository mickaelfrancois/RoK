using System.Globalization;

namespace Rok.Application.Features.Recap;

/// <summary>
/// The span a recap covers. The end is exclusive. Local bounds are unspecified-kind, UTC bounds are UTC.
/// </summary>
public sealed record RecapPeriod(DateTime StartLocal, DateTime EndLocal, DateTime StartUtc, DateTime EndUtc, bool IsFinal);

/// <summary>The recap put forward by the application: the December preview of the running year or the final recap of the previous year in January.</summary>
public sealed record RecapHighlightWindow(int Year, bool IsFinal)
{
    /// <summary>Stable key of the window, for example "2026-preview" or "2026-final": the preview and the final recap of a year are two distinct news.</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"{Year}-{(IsFinal ? "final" : "preview")}");
}

/// <summary>
/// Pure date rules of the yearly recap. Every calendar computation uses the time zone given by the caller.
/// </summary>
public static class RecapCalendar
{
    /// <summary>The first year that gets a recap.</summary>
    public const int FirstRecapYear = 2026;

    /// <summary>The number of counted listens a year needs to get a recap.</summary>
    public const int MinimumListens = 30;

    private const int PreviewMonth = 12;
    private const int FinalMonth = 1;

    /// <summary>True when the local month is December: the preview of the running year is available.</summary>
    public static bool IsPreviewAvailable(DateTimeOffset now, TimeZoneInfo zone)
    {
        DateTime local = ToLocal(now, zone);
        return local.Month == PreviewMonth && local.Year >= FirstRecapYear;
    }

    /// <summary>
    /// The recap to put forward at <paramref name="localNow"/> (a local time): the preview of the running year in December,
    /// the final recap of the previous year in January, null otherwise or before the first recap year.
    /// </summary>
    public static RecapHighlightWindow? GetHighlightWindow(DateTimeOffset localNow)
    {
        RecapHighlightWindow? window = localNow.Month switch
        {
            PreviewMonth => new RecapHighlightWindow(localNow.Year, false),
            FinalMonth => new RecapHighlightWindow(localNow.Year - 1, true),
            _ => null
        };

        return window is not null && window.Year >= FirstRecapYear ? window : null;
    }

    /// <summary>
    /// The period of the recap of <paramref name="year"/>, or null when the year has none: before the first recap year,
    /// in the future, or the running year outside December. A past year is final; the running year in December is a
    /// preview from 1 January up to today 00:00 local, excluded.
    /// </summary>
    public static RecapPeriod? GetPeriod(int year, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (year < FirstRecapYear) return null;

        DateTime local = ToLocal(now, zone);
        DateTime start = new(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

        if (year < local.Year)
        {
            DateTime end = new(year + 1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
            return new RecapPeriod(start, end, ToUtc(start, zone), ToUtc(end, zone), true);
        }

        if (year == local.Year && local.Month == PreviewMonth)
        {
            DateTime end = DateTime.SpecifyKind(local.Date, DateTimeKind.Unspecified);
            return new RecapPeriod(start, end, ToUtc(start, zone), ToUtc(end, zone), false);
        }

        return null;
    }

    /// <summary>
    /// The past years that still need a final snapshot, in ascending order: from the first recap year up to the year
    /// before the running one, minus the already frozen years.
    /// </summary>
    public static IReadOnlyList<int> YearsToFreeze(DateTimeOffset now, TimeZoneInfo zone, IReadOnlyCollection<int> frozenYears)
    {
        int currentYear = ToLocal(now, zone).Year;
        List<int> years = [];

        for (int year = FirstRecapYear; year < currentYear; year++)
        {
            if (!frozenYears.Contains(year)) years.Add(year);
        }

        return years;
    }

    private static DateTime ToLocal(DateTimeOffset now, TimeZoneInfo zone)
        => TimeZoneInfo.ConvertTime(now, zone).DateTime;

    private static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        DateTime unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified)) unspecified = unspecified.AddHours(1);

        return TimeZoneInfo.ConvertTimeToUtc(unspecified, zone);
    }
}