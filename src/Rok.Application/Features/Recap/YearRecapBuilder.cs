using Rok.Application.Features.Insights;

namespace Rok.Application.Features.Recap;

/// <summary>
/// Pure computation of a <see cref="YearRecapDto"/> from raw listening data. It never touches the database or the clock.
/// </summary>
public static class YearRecapBuilder
{
    private const int TopCount = 5;
    private const int TopTrackIdCount = 100;
    private const int ListCap = 10;
    private const int MonthsInYear = 12;
    private const double AverageMonthDays = 30.4375;

    /// <summary>
    /// Builds the recap of <paramref name="year"/> over [<paramref name="periodStart"/>, <paramref name="periodEnd"/>), both in local time.
    /// A listen is counted when it was not skipped. The profile and the badges use every event, as the monthly insights do.
    /// </summary>
    public static YearRecapDto Build(YearRecapSource source, int year, DateTime periodStart, DateTime periodEnd, bool isFinal)
    {
        List<RecapListeningEvent> all = source.Events
            .Where(e => e.Sample.PlayedAtLocal >= periodStart && e.Sample.PlayedAtLocal < periodEnd)
            .OrderBy(e => e.Sample.PlayedAtLocal)
            .ToList();
        List<RecapListeningEvent> counted = all.Where(e => !e.Sample.WasSkipped).ToList();

        List<RecapRankedItemDto> topArtists = Top(counted, e => e.Sample.ArtistId, ArtistItem, TopCount);
        (RecapTotalsDto? previousTotals, bool previousIsPartial) = BuildPreviousTotals(source.PreviousSnapshot, periodEnd, year, isFinal);

        return new YearRecapDto
        {
            Year = year,
            IsFinal = isFinal,
            PeriodEndLocal = periodEnd,
            Totals = BuildTotals(counted),
            PreviousTotals = previousTotals,
            PreviousTotalsIsPartial = previousIsPartial,
            TopTracks = Top(counted, e => e.Sample.TrackId, TrackItem, TopCount),
            TopArtists = topArtists,
            TopAlbums = Top(counted, e => e.Sample.AlbumId, AlbumItem, TopCount),
            TopGenres = Top(counted, e => e.Sample.GenreId, GenreItem, TopCount, minutesFirst: true),
            Months = BuildMonths(counted),
            ArtistRace = BuildArtistRace(counted, topArtists),
            CalendarDays = BuildCalendarDays(counted),
            Rhythms = BuildRhythms(counted),
            Discoveries = BuildDiscoveries(source, counted, year),
            Loyalty = BuildLoyalty(source, counted, year),
            Decades = BuildDecades(counted),
            Profile = BuildProfile(all, isFinal, periodStart, periodEnd),
            Artists = BuildArtists(counted),
            TopTrackIds = Top(counted, e => e.Sample.TrackId, TrackItem, TopTrackIdCount).Select(t => t.Id).ToList()
        };
    }

    private static RecapTotalsDto BuildTotals(List<RecapListeningEvent> counted) => new()
    {
        Listens = counted.Count,
        Minutes = Minutes(counted),
        Tracks = counted.Select(e => e.Sample.TrackId).Distinct().Count(),
        Artists = counted.Where(e => e.Sample.ArtistId.HasValue).Select(e => e.Sample.ArtistId).Distinct().Count(),
        Albums = counted.Where(e => e.Sample.AlbumId.HasValue).Select(e => e.Sample.AlbumId).Distinct().Count(),
        Genres = counted.Where(e => e.Sample.GenreId.HasValue).Select(e => e.Sample.GenreId).Distinct().Count(),
        ActiveDays = counted.Select(e => e.Sample.PlayedAtLocal.Date).Distinct().Count()
    };

    private static (RecapTotalsDto? Totals, bool IsPartial) BuildPreviousTotals(YearRecapDto? previous, DateTime periodEnd, int year, bool isFinal)
    {
        if (previous is null) return (null, false);
        if (isFinal) return (previous.Totals, false);

        int endMonth = periodEnd.Year == year ? periodEnd.Month : MonthsInYear + 1;
        List<RecapMonthDto> sameMonths = previous.Months.Where(m => m.Month < endMonth).ToList();

        return (new RecapTotalsDto { Listens = sameMonths.Sum(m => m.Listens), Minutes = sameMonths.Sum(m => m.Minutes) }, true);
    }

    private static List<RecapMonthDto> BuildMonths(List<RecapListeningEvent> counted)
    {
        List<RecapMonthDto> months = [];

        for (int month = 1; month <= MonthsInYear; month++)
        {
            List<RecapListeningEvent> inMonth = counted.Where(e => e.Sample.PlayedAtLocal.Month == month).ToList();
            months.Add(new RecapMonthDto
            {
                Month = month,
                Listens = inMonth.Count,
                Minutes = Minutes(inMonth),
                TopArtist = Top(inMonth, e => e.Sample.ArtistId, ArtistItem, 1).FirstOrDefault()
            });
        }

        return months;
    }

    private static List<RecapArtistRaceDto> BuildArtistRace(List<RecapListeningEvent> counted, List<RecapRankedItemDto> topArtists)
    {
        Dictionary<long, List<int>> ranksByArtist = topArtists.ToDictionary(a => a.Id, _ => new List<int>());
        Dictionary<long, (int Listens, long Seconds)> cumulative = [];

        for (int month = 1; month <= MonthsInYear; month++)
        {
            foreach (RecapListeningEvent e in counted.Where(e => e.Sample.PlayedAtLocal.Month == month && e.Sample.ArtistId.HasValue))
            {
                long artistId = e.Sample.ArtistId!.Value;
                (int listens, long seconds) = cumulative.GetValueOrDefault(artistId);
                cumulative[artistId] = (listens + 1, seconds + e.Sample.DurationPlayed);
            }

            List<long> ranking = cumulative
                .OrderByDescending(c => c.Value.Listens)
                .ThenByDescending(c => c.Value.Seconds)
                .ThenBy(c => c.Key)
                .Select(c => c.Key)
                .ToList();

            foreach (KeyValuePair<long, List<int>> entry in ranksByArtist)
            {
                entry.Value.Add(ranking.IndexOf(entry.Key) + 1);
            }
        }

        return topArtists
            .Select(a => new RecapArtistRaceDto { ArtistId = a.Id, Name = a.Name, CumulativeRanks = ranksByArtist[a.Id] })
            .ToList();
    }

    private static List<RecapCalendarDayDto> BuildCalendarDays(List<RecapListeningEvent> counted) => counted
        .GroupBy(e => e.Sample.PlayedAtLocal.Date)
        .OrderBy(g => g.Key)
        .Select(g => new RecapCalendarDayDto { Date = DateOnly.FromDateTime(g.Key), Listens = g.Count(), Minutes = Minutes(g) })
        .ToList();

    private static RecapRhythmsDto BuildRhythms(List<RecapListeningEvent> counted)
    {
        List<ListeningEventSample> samples = counted.Select(e => e.Sample).ToList();
        List<RecapCalendarDayDto> days = BuildCalendarDays(counted);
        IGrouping<DayOfWeek, RecapListeningEvent>? peakDay = counted
            .GroupBy(e => e.Sample.PlayedAtLocal.DayOfWeek)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .FirstOrDefault();

        return new RecapRhythmsDto
        {
            PeakHour = ListeningMetricsCalculator.GlobalPeakHour(samples),
            PeakDayOfWeek = peakDay?.Key,
            Seasons = BuildSeasons(counted),
            LongestStreakDays = LongestStreak(days),
            RecordDay = days.OrderByDescending(d => d.Listens).ThenByDescending(d => d.Minutes).ThenBy(d => d.Date).FirstOrDefault(),
            FirstListen = Moment(counted.FirstOrDefault()),
            LastListen = Moment(counted.LastOrDefault())
        };
    }

    private static List<RecapSeasonDto> BuildSeasons(List<RecapListeningEvent> counted) => Enum.GetValues<RecapSeason>()
        .Select(season =>
        {
            List<RecapListeningEvent> inSeason = counted.Where(e => SeasonOf(e.Sample.PlayedAtLocal.Month) == season).ToList();
            return new RecapSeasonDto { Season = season, Listens = inSeason.Count, Minutes = Minutes(inSeason) };
        })
        .ToList();

    private static RecapSeason SeasonOf(int month) => month switch
    {
        12 or 1 or 2 => RecapSeason.Winter,
        >= 3 and <= 5 => RecapSeason.Spring,
        >= 6 and <= 8 => RecapSeason.Summer,
        _ => RecapSeason.Autumn
    };

    private static int LongestStreak(List<RecapCalendarDayDto> days)
    {
        int longest = 0;
        int current = 0;
        DateOnly? previous = null;

        foreach (RecapCalendarDayDto day in days)
        {
            current = previous.HasValue && day.Date == previous.Value.AddDays(1) ? current + 1 : 1;
            longest = Math.Max(longest, current);
            previous = day.Date;
        }

        return longest;
    }

    private static RecapMomentDto? Moment(RecapListeningEvent? e) => e is null
        ? null
        : new RecapMomentDto
        {
            TrackId = e.Sample.TrackId,
            Title = e.TrackTitle,
            ArtistName = e.ArtistName,
            AlbumId = e.Sample.AlbumId,
            PlayedAtLocal = e.Sample.PlayedAtLocal
        };

    private static RecapDiscoveriesDto BuildDiscoveries(YearRecapSource source, List<RecapListeningEvent> counted, int year)
    {
        if (source.PreviousSnapshot is null)
        {
            return new RecapDiscoveriesDto { AddedTracks = source.AddedTracks, AddedAlbums = source.AddedAlbums };
        }

        List<RecapListeningEvent> newArtistEvents = counted.Where(e => IsFirstListenInYear(source.FirstListenByArtist, e.Sample.ArtistId, year)).ToList();
        List<RecapListeningEvent> newAlbumEvents = counted.Where(e => IsFirstListenInYear(source.FirstListenByAlbum, e.Sample.AlbumId, year)).ToList();

        return new RecapDiscoveriesDto
        {
            AddedTracks = source.AddedTracks,
            AddedAlbums = source.AddedAlbums,
            NewArtists = Top(newArtistEvents, e => e.Sample.ArtistId, ArtistItem, ListCap),
            NewArtistCount = newArtistEvents.Select(e => e.Sample.ArtistId).Distinct().Count(),
            NewAlbums = Top(newAlbumEvents, e => e.Sample.AlbumId, AlbumItem, ListCap),
            NewAlbumCount = newAlbumEvents.Select(e => e.Sample.AlbumId).Distinct().Count()
        };
    }

    private static bool IsFirstListenInYear(IReadOnlyDictionary<long, DateTime> firstListens, long? id, int year)
        => id.HasValue && firstListens.TryGetValue(id.Value, out DateTime first) && first.Year == year;

    private static RecapLoyaltyDto? BuildLoyalty(YearRecapSource source, List<RecapListeningEvent> counted, int year)
    {
        if (source.PreviousSnapshot is null) return null;

        Dictionary<int, HashSet<long>> artistsByYear = source.OlderSnapshots
            .Append(source.PreviousSnapshot)
            .DistinctBy(s => s.Year)
            .ToDictionary(s => s.Year, s => s.Artists.Select(a => a.Id).ToHashSet());
        List<RecapRankedItemDto> yearArtists = Top(counted, e => e.Sample.ArtistId, ArtistItem, int.MaxValue);
        List<RecapLoyalArtistDto> faithful = [];
        List<RecapLoyalArtistDto> returning = [];

        foreach (RecapRankedItemDto artist in yearArtists)
        {
            if (artistsByYear.TryGetValue(year - 1, out HashSet<long>? previousArtists) && previousArtists.Contains(artist.Id))
            {
                faithful.Add(LoyalArtist(artist, ConsecutiveYears(artistsByYear, artist.Id, year), year - 1));
                continue;
            }

            int[] olderYears = artistsByYear.Where(p => p.Key < year - 1 && p.Value.Contains(artist.Id)).Select(p => p.Key).ToArray();
            if (olderYears.Length > 0) returning.Add(LoyalArtist(artist, 1, olderYears.Max()));
        }

        return new RecapLoyaltyDto { Faithful = faithful.Take(ListCap).ToList(), Returning = returning.Take(ListCap).ToList() };
    }

    private static int ConsecutiveYears(Dictionary<int, HashSet<long>> artistsByYear, long artistId, int year)
    {
        int years = 1;

        for (int y = year - 1; artistsByYear.TryGetValue(y, out HashSet<long>? artists) && artists.Contains(artistId); y--)
        {
            years++;
        }

        return years;
    }

    private static RecapLoyalArtistDto LoyalArtist(RecapRankedItemDto artist, int consecutiveYears, int lastSeenYear) => new()
    {
        ArtistId = artist.Id,
        Name = artist.Name,
        Listens = artist.Listens,
        ConsecutiveYears = consecutiveYears,
        LastSeenYear = lastSeenYear
    };

    private static List<RecapDecadeDto> BuildDecades(List<RecapListeningEvent> counted)
    {
        if (counted.Count == 0) return [];

        return counted
            .GroupBy(e => e.AlbumYear is > 0 ? e.AlbumYear / 10 * 10 : null)
            .OrderBy(g => g.Key is null)
            .ThenBy(g => g.Key)
            .Select(g => new RecapDecadeDto { Decade = g.Key, Listens = g.Count(), Percent = (double)g.Count() / counted.Count * 100 })
            .ToList();
    }

    private static RecapProfileDto BuildProfile(List<RecapListeningEvent> all, bool isFinal, DateTime periodStart, DateTime periodEnd)
    {
        List<ListeningEventSample> samples = all.Select(e => e.Sample).ToList();
        int longSessionCount = ListeningMetricsCalculator.DetectSessions(samples).Count(s => s.IsLong);
        int artistsPlayed = samples.Where(s => s.ArtistId.HasValue).Select(s => s.ArtistId).Distinct().Count();
        double skipRate = ListeningMetricsCalculator.SkipRate(samples);
        double replayRate = ListeningMetricsCalculator.ReplayRate(samples);
        int peakHour = ListeningMetricsCalculator.GlobalPeakHour(samples);
        double periodMonths = isFinal ? MonthsInYear : Math.Max(1, (periodEnd - periodStart).TotalDays / AverageMonthDays);
        ListeningMetrics metrics = new(skipRate, replayRate, artistsPlayed, longSessionCount, peakHour);

        return new RecapProfileDto
        {
            Profile = ListeningMetricsCalculator.ComputeProfile(metrics, periodMonths),
            Badges = ListeningMetricsCalculator.ComputeBadges(metrics, ListeningMetricsCalculator.FidelityRate(samples)),
            SkipRate = skipRate,
            ReplayRate = replayRate,
            LongSessionCount = longSessionCount
        };
    }

    private static List<RecapArtistDto> BuildArtists(List<RecapListeningEvent> counted) => counted
        .Where(e => e.Sample.ArtistId.HasValue)
        .GroupBy(e => e.Sample.ArtistId!.Value)
        .Select(g => new RecapArtistDto { Id = g.Key, Name = g.First().ArtistName })
        .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
        .ThenBy(a => a.Id)
        .ToList();

    private static long Minutes(IEnumerable<RecapListeningEvent> events) => events.Sum(e => e.Sample.DurationPlayed) / 60;

    private static List<RecapRankedItemDto> Top(
        IEnumerable<RecapListeningEvent> events,
        Func<RecapListeningEvent, long?> key,
        Func<long, List<RecapListeningEvent>, RecapRankedItemDto> create,
        int take,
        bool minutesFirst = false)
    {
        var groups = events
            .Where(e => key(e).HasValue)
            .GroupBy(e => key(e)!.Value)
            .Select(g => new { Id = g.Key, Events = g.ToList(), Seconds = g.Sum(e => e.Sample.DurationPlayed) })
            .ToList();

        IOrderedEnumerable<(long Id, List<RecapListeningEvent> Events, long Seconds)> ordered = minutesFirst
            ? groups.Select(g => (g.Id, g.Events, g.Seconds)).OrderByDescending(g => g.Seconds).ThenByDescending(g => g.Events.Count)
            : groups.Select(g => (g.Id, g.Events, g.Seconds)).OrderByDescending(g => g.Events.Count).ThenByDescending(g => g.Seconds);

        return ordered.ThenBy(g => g.Id).Take(take).Select(g => create(g.Id, g.Events)).ToList();
    }

    private static RecapRankedItemDto TrackItem(long id, List<RecapListeningEvent> events) => Item(id, events, events[0].TrackTitle, events[0].ArtistName, events[0].Sample.AlbumId);

    private static RecapRankedItemDto ArtistItem(long id, List<RecapListeningEvent> events)
    {
        long? coverAlbumId = events
            .Where(e => e.Sample.AlbumId.HasValue)
            .GroupBy(e => e.Sample.AlbumId!.Value)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Select(g => (long?)g.Key)
            .FirstOrDefault();

        return Item(id, events, events[0].ArtistName, string.Empty, coverAlbumId);
    }

    private static RecapRankedItemDto AlbumItem(long id, List<RecapListeningEvent> events) => Item(id, events, events[0].AlbumName, events[0].ArtistName, id);

    private static RecapRankedItemDto GenreItem(long id, List<RecapListeningEvent> events) => Item(id, events, events[0].Sample.GenreName, string.Empty, null);

    private static RecapRankedItemDto Item(long id, List<RecapListeningEvent> events, string name, string subtitle, long? albumId) => new()
    {
        Id = id,
        Name = name,
        Subtitle = subtitle,
        AlbumId = albumId,
        Listens = events.Count,
        Minutes = Minutes(events)
    };
}