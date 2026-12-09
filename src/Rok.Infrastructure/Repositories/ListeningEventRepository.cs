using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Features.Insights;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Recap;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Infrastructure.Repositories;

public class ListeningEventRepository(IDbConnection connection, [FromKeyedServices("BackgroundConnection")] IDbConnection backgroundConnection, ILogger<ListeningEventRepository> logger, TimeProvider timeProvider) : GenericRepository<ListeningEventEntity>(connection, backgroundConnection, null, logger, timeProvider), IListeningEventRepository
{
    public override string GetTableName()
    {
        return "listeningevents";
    }

    public async Task<InsightsDto> GetInsightsAsync(DateTime month)
    {
        DateTime localMonth = month.Kind == DateTimeKind.Utc ? ToLocal(month) : month;
        DateTime startDate = new(localMonth.Year, localMonth.Month, 1);
        DateTime endDate = ToUtc(startDate.AddMonths(1)).AddTicks(-1);
        DateTime previousStart = ToUtc(startDate.AddMonths(-1));

        IEnumerable<RawListeningEvent> rows = await _connection.QueryAsync<RawListeningEvent>(RawListeningEventsSql, new { previousStart, endDate });

        List<RawListeningEvent> allEvents = rows.Select(e => e with { PlayedAt = ToLocal(e.PlayedAt) }).ToList();
        List<RawListeningEvent> currentEvents = allEvents.Where(e => e.PlayedAt >= startDate).ToList();
        List<RawListeningEvent> previousEvents = allEvents.Where(e => e.PlayedAt < startDate).ToList();

        List<ListeningEventSample> currentSamples = currentEvents.Select(e => e.ToSample()).ToList();
        List<ListeningSession> currentSessions = ListeningMetricsCalculator.DetectSessions(currentSamples);
        List<ListeningSession> previousSessions = ListeningMetricsCalculator.DetectSessions(previousEvents.Select(e => e.ToSample()).ToList());
        List<TrackInsightDto> topTracks = GetTopArtists(currentEvents, currentSessions);
        List<AlbumInsightDto> topAlbums = GetTopAlbums(currentEvents, currentSessions);
        List<GenreInsightDto> topGenres = GetTopGenres(currentEvents, currentSessions);
        List<HeatmapCellDto> heatmapCells = GetHeatmap(currentEvents);

        int artistsPlayed = currentEvents.Where(e => e.ArtistId.HasValue).Select(e => e.ArtistId).Distinct().Count();
        int longSessionCount = currentSessions.Count(s => s.IsLong);
        double skipRate = ListeningMetricsCalculator.SkipRate(currentSamples);
        double replayRate = ListeningMetricsCalculator.ReplayRate(currentSamples);
        int globalPeakHour = ListeningMetricsCalculator.GlobalPeakHour(currentSamples);
        double fidelityRate = ListeningMetricsCalculator.FidelityRate(currentSamples);
        ListeningMetrics metrics = new(skipRate, replayRate, artistsPlayed, longSessionCount, globalPeakHour);

        return new InsightsDto
        {
            SessionCount = currentSessions.Count,
            PreviousSessionCount = previousSessions.Count,
            PlayDuration = (int)currentEvents.Where(e => !e.WasSkipped).Sum(e => e.DurationPlayed),
            PreviousPlayDuration = (int)previousEvents.Where(e => !e.WasSkipped).Sum(e => e.DurationPlayed),
            TracksPlayed = currentEvents.Select(e => e.TrackId).Distinct().Count(),
            PreviousTracksPlayed = previousEvents.Select(e => e.TrackId).Distinct().Count(),
            ArtistsPlayed = currentEvents.Where(e => e.ArtistId.HasValue).Select(e => e.ArtistId).Distinct().Count(),
            PreviousArtistsPlayed = previousEvents.Where(e => e.ArtistId.HasValue).Select(e => e.ArtistId).Distinct().Count(),
            AlbumsPlayed = currentEvents.Where(e => e.AlbumId.HasValue).Select(e => e.AlbumId).Distinct().Count(),
            PreviousAlbumsPlayed = previousEvents.Where(e => e.AlbumId.HasValue).Select(e => e.AlbumId).Distinct().Count(),
            GenresPlayed = currentEvents.Where(e => e.GenreId.HasValue).Select(e => e.GenreId).Distinct().Count(),
            PreviousGenresPlayed = previousEvents.Where(e => e.GenreId.HasValue).Select(e => e.GenreId).Distinct().Count(),
            TopTracks = topTracks,
            TopAlbums = topAlbums,
            TopGenres = topGenres,
            HeatmapCells = heatmapCells,
            SkipRate = skipRate,
            ReplayRate = replayRate,
            LongSessionCount = longSessionCount,
            GlobalPeakHour = globalPeakHour,
            ListeningProfile = ListeningMetricsCalculator.ComputeProfile(metrics),
            Badges = ListeningMetricsCalculator.ComputeBadges(metrics, fidelityRate),
            SessionStats = GetSessionStats(currentSessions)
        };
    }

    public Task<int> CountListensAsync(DateTime startUtc, DateTime endUtc)
    {
        return _connection.ExecuteScalarAsync<int>(CountListensSql, new { startUtc, endUtc });
    }

    public async Task<YearRecapSource> GetYearRecapSourceAsync(DateTime startUtc, DateTime endUtc)
    {
        IEnumerable<RawRecapEvent> rows = await _connection.QueryAsync<RawRecapEvent>(RecapEventsSql, new { startUtc, endUtc });
        IEnumerable<RawFirstListen> artistFirsts = await _connection.QueryAsync<RawFirstListen>(FirstListenByArtistSql);
        IEnumerable<RawFirstListen> albumFirsts = await _connection.QueryAsync<RawFirstListen>(FirstListenByAlbumSql);
        int addedTracks = await _connection.ExecuteScalarAsync<int>(AddedTracksSql, new { startUtc, endUtc });
        int addedAlbums = await _connection.ExecuteScalarAsync<int>(AddedAlbumsSql, new { startUtc, endUtc });
        int addedArtists = await _connection.ExecuteScalarAsync<int>(AddedArtistsSql, new { startUtc, endUtc });
        int addedGenres = await _connection.ExecuteScalarAsync<int>(AddedGenresSql, new { startUtc, endUtc });
        int createdPlaylists = await _connection.ExecuteScalarAsync<int>(CreatedPlaylistsSql, new { startUtc, endUtc });

        List<RecapListeningEvent> events = rows.Select(e => e.ToRecapEvent(ToLocal(e.PlayedAt))).ToList();
        Dictionary<long, DateTime> firstByArtist = artistFirsts.ToDictionary(f => f.Id, f => ToLocal(f.FirstPlayedAt));
        Dictionary<long, DateTime> firstByAlbum = albumFirsts.ToDictionary(f => f.Id, f => ToLocal(f.FirstPlayedAt));

        return new YearRecapSource(events, firstByArtist, firstByAlbum, addedTracks, addedAlbums, addedArtists, addedGenres, createdPlaylists, null, []);
    }

    public async Task<ListeningStatsDto> GetAlbumListeningStatsAsync(long albumId)
    {
        IEnumerable<RawScopedListeningEvent> rows = await _connection.QueryAsync<RawScopedListeningEvent>(AlbumListeningEventsSql, new { albumId });

        return BuildListeningStats(rows.ToList());
    }

    public async Task<ListeningStatsDto> GetArtistListeningStatsAsync(long artistId)
    {
        IEnumerable<RawScopedListeningEvent> rows = await _connection.QueryAsync<RawScopedListeningEvent>(ArtistListeningEventsSql, new { artistId });

        return BuildListeningStats(rows.ToList());
    }

    private ListeningStatsDto BuildListeningStats(List<RawScopedListeningEvent> events)
    {
        List<RawScopedListeningEvent> playedEvents = events.Where(e => !e.WasSkipped).ToList();
        List<RawScopedListeningEvent> completedEvents = playedEvents.Where(e => e.DurationPlayed * 2 >= e.DurationTotal).ToList();

        return new ListeningStatsDto
        {
            CompletedListenCount = completedEvents.Count,
            TotalDurationPlayedSeconds = playedEvents.Sum(e => e.DurationPlayed),
            FirstListenedAt = playedEvents.Count > 0 ? DateTime.SpecifyKind(playedEvents.Min(e => e.PlayedAt), DateTimeKind.Utc) : null,
            LastListenedAt = playedEvents.Count > 0 ? DateTime.SpecifyKind(playedEvents.Max(e => e.PlayedAt), DateTimeKind.Utc) : null,
            PeakHour = GetScopedPeakHour(playedEvents),
            MonthlyListens = GetMonthlyListens(completedEvents),
            ListenedTrackIds = completedEvents.Select(e => e.TrackId).Distinct().ToList(),
            ListenedAlbumIds = completedEvents.Where(e => e.AlbumId.HasValue).Select(e => e.AlbumId!.Value).Distinct().ToList(),
            CompletedListenCountByTrackId = completedEvents.GroupBy(e => e.TrackId).ToDictionary(g => g.Key, g => g.Count())
        };
    }

    private DateTime ToLocal(DateTime utc)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeProvider.LocalTimeZone);
    }

    private DateTime ToUtc(DateTime local)
    {
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), _timeProvider.LocalTimeZone);
    }

    private int GetScopedPeakHour(List<RawScopedListeningEvent> events)
    {
        if (events.Count == 0) return -1;
        return events
            .GroupBy(e => ToLocal(e.PlayedAt).Hour)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .First().Key;
    }

    private List<MonthlyListenCountDto> GetMonthlyListens(List<RawScopedListeningEvent> completedEvents)
    {
        DateTime now = ToLocal(_timeProvider.GetUtcNow().UtcDateTime);
        DateTime currentMonth = new(now.Year, now.Month, 1);

        Dictionary<(int Year, int Month), int> counts = completedEvents
            .Select(e => ToLocal(e.PlayedAt))
            .GroupBy(playedAt => (playedAt.Year, playedAt.Month))
            .ToDictionary(g => g.Key, g => g.Count());

        List<MonthlyListenCountDto> months = new(12);
        for (int offset = 11; offset >= 0; offset--)
        {
            DateTime month = currentMonth.AddMonths(-offset);
            months.Add(new MonthlyListenCountDto
            {
                Year = month.Year,
                Month = month.Month,
                Count = counts.TryGetValue((month.Year, month.Month), out int count) ? count : 0
            });
        }

        return months;
    }

    private static List<TrackInsightDto> GetTopArtists(List<RawListeningEvent> currentEvents, List<ListeningSession> currentSessions)
    {
        int take = 5;

        return currentEvents
                    .Where(e => !e.WasSkipped)
                    .GroupBy(e => e.TrackId)
                    .OrderByDescending(g => g.Count())
                    .Take(take)
                    .Select(g =>
                    {
                        int peakHour = g.GroupBy(e => e.PlayedAt.Hour)
                                        .OrderByDescending(h => h.Count())
                                        .ThenBy(h => h.Key)
                                        .First().Key;
                        return new TrackInsightDto
                        {
                            Title = g.First().Title,
                            ArtistName = g.First().ArtistName,
                            PlayCount = g.Count(),
                            LongSessionCount = currentSessions.Count(s => s.IsLong && s.ContainsTrack(g.Key)),
                            PeakHour = peakHour
                        };
                    })
                    .ToList();
    }

    private static List<AlbumInsightDto> GetTopAlbums(List<RawListeningEvent> currentEvents, List<ListeningSession> currentSessions)
    {
        int take = 5;

        return currentEvents
                    .Where(e => !e.WasSkipped && e.AlbumId.HasValue)
                    .GroupBy(e => e.AlbumId!.Value)
                    .OrderByDescending(g => g.Count())
                    .Take(take)
                    .Select(g =>
                    {
                        int peakHour = g.GroupBy(e => e.PlayedAt.Hour)
                                        .OrderByDescending(h => h.Count())
                                        .ThenBy(h => h.Key)
                                        .First().Key;
                        return new AlbumInsightDto
                        {
                            Title = g.First().AlbumName,
                            ArtistName = g.First().ArtistName,
                            PlayCount = g.Count(),
                            LongSessionCount = currentSessions.Count(s => s.IsLong && s.ContainsAlbum(g.Key)),
                            PeakHour = peakHour,
                            DominantTitle = g.GroupBy(e => e.Title)
                                            .OrderByDescending(t => t.Count())
                                            .ThenBy(t => t.Key)
                                            .First().Key
                        };
                    })
                    .ToList();
    }

    private static List<GenreInsightDto> GetTopGenres(List<RawListeningEvent> currentEvents, List<ListeningSession> currentSessions)
    {
        int take = 3;

        List<RawListeningEvent> genreEvents = currentEvents
            .Where(e => !e.WasSkipped && e.GenreId.HasValue)
            .ToList();

        long totalSecondsAllGenres = genreEvents.Sum(e => e.DurationPlayed);

        return genreEvents
                    .GroupBy(e => e.GenreId!.Value)
                    .OrderByDescending(g => g.Sum(e => e.DurationPlayed))
                    .ThenByDescending(g => g.Count())
                    .Take(take)
                    .Select((g, index) =>
                    {
                        int peakHour = g.GroupBy(e => e.PlayedAt.Hour)
                                        .OrderByDescending(h => h.Count())
                                        .ThenBy(h => h.Key)
                                        .First().Key;
                        long genreSeconds = g.Sum(e => e.DurationPlayed);
                        return new GenreInsightDto
                        {
                            Rank = index + 1,
                            GenreName = g.First().GenreName,
                            PlayCount = g.Count(),
                            LongSessionCount = currentSessions.Count(s => s.IsLong && s.ContainsGenre(g.Key)),
                            PeakHour = peakHour,
                            DominantTitle = g.GroupBy(e => e.Title)
                                            .OrderByDescending(t => t.Count())
                                            .ThenBy(t => t.Key)
                                            .First().Key,
                            PlayPercentage = totalSecondsAllGenres > 0
                                ? (double)genreSeconds / totalSecondsAllGenres * 100
                                : 0
                        };
                    })
                    .ToList();
    }

    private static List<HeatmapCellDto> GetHeatmap(List<RawListeningEvent> currentEvents)
    {
        Dictionary<(int day, int hour), int> heatmapCounts = currentEvents
                    .GroupBy(e => (day: ((int)e.PlayedAt.DayOfWeek + 6) % 7, hour: e.PlayedAt.Hour))
                    .ToDictionary(g => g.Key, g => g.Count());

        List<HeatmapCellDto> heatmapCells = new();
        for (int day = 0; day < 7; day++)
        {
            for (int hour = 0; hour < 24; hour++)
            {
                heatmapCells.Add(new HeatmapCellDto
                {
                    DayOfWeek = day,
                    Hour = hour,
                    Count = heatmapCounts.TryGetValue((day, hour), out int c) ? c : 0
                });
            }
        }

        return heatmapCells;
    }

    private static SessionStatsDto GetSessionStats(List<ListeningSession> sessions)
    {
        if (sessions.Count == 0)
            return new SessionStatsDto();

        long maxDuration = sessions.Max(s => s.TotalDurationSeconds);
        double averageTracks = sessions.Average(s => s.TrackCount);

        int nocturnalCount = sessions.Count(s => s.StartedAt.Hour >= 21 || s.StartedAt.Hour < 6);
        double nocturnalPercentage = (double)nocturnalCount / sessions.Count * 100;

        int mostCommonStartHour = sessions
            .GroupBy(s => s.StartedAt.Hour)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .First().Key;

        ListeningSession mostIntenseSession = sessions
            .OrderByDescending(s => s.TrackCount)
            .ThenByDescending(s => s.TotalDurationSeconds)
            .First();

        IGrouping<int, ListeningSession> mostActiveDayGroup = sessions
            .GroupBy(s => ((int)s.StartedAt.DayOfWeek + 6) % 7)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .First();

        return new SessionStatsDto
        {
            MaxDurationSeconds = maxDuration,
            AverageTracksPerSession = averageTracks,
            NocturnalSessionPercentage = nocturnalPercentage,
            MostCommonStartHour = mostCommonStartHour,
            MostIntenseSession = new IntenseSessionDto
            {
                DurationSeconds = mostIntenseSession.TotalDurationSeconds,
                TrackCount = mostIntenseSession.TrackCount,
                DominantGenre = mostIntenseSession.DominantGenre
            },
            MostActiveDayOfWeek = mostActiveDayGroup.Key,
            MostActiveDaySessionCount = mostActiveDayGroup.Count()
        };
    }

    private const string RawListeningEventsSql =
        """
            SELECT
                le.TrackId,
                le.ArtistId,
                le.AlbumId,
                le.GenreId,
                le.PlayedAt,
                le.WasSkipped,
                le.DurationPlayed,
                t.Title,
                a.Name AS ArtistName,
                al.Name AS AlbumName,
                g.Name AS GenreName
            FROM ListeningEvents le
            INNER JOIN Tracks  t ON t.Id = le.TrackId
            LEFT  JOIN Artists a ON a.Id = le.ArtistId
            LEFT  JOIN Albums  al ON al.Id = le.AlbumId
            LEFT  JOIN Genres g ON g.Id = le.GenreId
            WHERE le.PlayedAt >= @previousStart
              AND le.PlayedAt <= @endDate
            ORDER BY le.PlayedAt ASC;
            """;

    private const string CountListensSql =
        """
            SELECT COUNT(*)
            FROM ListeningEvents
            WHERE wasSkipped = 0
              AND playedAt >= @startUtc
              AND playedAt < @endUtc;
            """;

    private const string RecapEventsSql =
        """
            SELECT
                le.TrackId,
                le.ArtistId,
                le.AlbumId,
                le.GenreId,
                le.PlayedAt,
                le.WasSkipped,
                le.DurationPlayed,
                t.Title,
                a.Name AS ArtistName,
                al.Name AS AlbumName,
                al.Year AS AlbumYear,
                al.ArtistId AS AlbumArtistId,
                g.Name AS GenreName
            FROM ListeningEvents le
            INNER JOIN Tracks  t ON t.Id = le.TrackId
            LEFT  JOIN Artists a ON a.Id = le.ArtistId
            LEFT  JOIN Albums  al ON al.Id = le.AlbumId
            LEFT  JOIN Genres g ON g.Id = le.GenreId
            WHERE le.PlayedAt >= @startUtc
              AND le.PlayedAt < @endUtc
            ORDER BY le.PlayedAt ASC;
            """;

    // First listens ignore skipped events, like every other count of the recap.
    private const string FirstListenByArtistSql =
        """
            SELECT ArtistId AS Id, MIN(PlayedAt) AS FirstPlayedAt
            FROM ListeningEvents
            WHERE ArtistId IS NOT NULL AND WasSkipped = 0
            GROUP BY ArtistId;
            """;

    private const string FirstListenByAlbumSql =
        """
            SELECT AlbumId AS Id, MIN(PlayedAt) AS FirstPlayedAt
            FROM ListeningEvents
            WHERE AlbumId IS NOT NULL AND WasSkipped = 0
            GROUP BY AlbumId;
            """;

    private const string AddedTracksSql = "SELECT COUNT(*) FROM Tracks WHERE CreatDate >= @startUtc AND CreatDate < @endUtc;";

    private const string AddedAlbumsSql = "SELECT COUNT(*) FROM Albums WHERE CreatDate >= @startUtc AND CreatDate < @endUtc;";

    private const string AddedArtistsSql = "SELECT COUNT(*) FROM Artists WHERE CreatDate >= @startUtc AND CreatDate < @endUtc;";

    private const string AddedGenresSql = "SELECT COUNT(*) FROM Genres WHERE CreatDate >= @startUtc AND CreatDate < @endUtc;";

    private const string CreatedPlaylistsSql = "SELECT COUNT(*) FROM Playlists WHERE CreatDate >= @startUtc AND CreatDate < @endUtc;";

    private const string AlbumListeningEventsSql =
        """
            SELECT
                le.TrackId,
                le.AlbumId,
                le.PlayedAt,
                le.WasSkipped,
                le.DurationPlayed,
                le.DurationTotal
            FROM ListeningEvents le
            WHERE le.AlbumId = @albumId;
            """;

    // The artist scope covers events credited to the artist as track artist plus events on the
    // artist's discography: compilation tracks carry their own artist id on listening events.
    // Two UNION branches keep both lookups on their indexes (an OR across the join would force
    // a full scan of ListeningEvents); le.Id makes rows unique so UNION only dedups the overlap.
    private const string ArtistListeningEventsSql =
        """
            SELECT le.Id, le.TrackId, le.AlbumId, le.PlayedAt, le.WasSkipped, le.DurationPlayed, le.DurationTotal
            FROM ListeningEvents le
            WHERE le.ArtistId = @artistId
            UNION
            SELECT le.Id, le.TrackId, le.AlbumId, le.PlayedAt, le.WasSkipped, le.DurationPlayed, le.DurationTotal
            FROM ListeningEvents le
            INNER JOIN Albums a ON a.Id = le.AlbumId
            WHERE a.ArtistId = @artistId;
            """;

    private sealed record RawScopedListeningEvent
    {
        public long TrackId { get; set; } = default;
        public long? AlbumId { get; set; } = null;
        public DateTime PlayedAt { get; set; } = DateTime.MinValue;
        public bool WasSkipped { get; set; } = false;
        public long DurationPlayed { get; set; } = 0;
        public long DurationTotal { get; set; } = 0;
    }

    private sealed record RawFirstListen
    {
        public long Id { get; set; } = default;
        public DateTime FirstPlayedAt { get; set; } = DateTime.MinValue;
    }

    private sealed record RawRecapEvent
    {
        public long TrackId { get; set; } = default;
        public long? ArtistId { get; set; } = null;
        public long? AlbumId { get; set; } = null;
        public long? GenreId { get; set; } = null;
        public DateTime PlayedAt { get; set; } = DateTime.MinValue;
        public bool WasSkipped { get; set; } = false;
        public long DurationPlayed { get; set; } = 0;
        public string Title { get; set; } = string.Empty;
        public string ArtistName { get; set; } = string.Empty;
        public string AlbumName { get; set; } = string.Empty;
        public int? AlbumYear { get; set; } = null;
        public long? AlbumArtistId { get; set; } = null;
        public string GenreName { get; set; } = string.Empty;

        public RecapListeningEvent ToRecapEvent(DateTime playedAtLocal)
            => new(new ListeningEventSample(TrackId, ArtistId, AlbumId, GenreId, playedAtLocal, WasSkipped, DurationPlayed, GenreName), Title, ArtistName, AlbumName, AlbumYear, AlbumArtistId);
    }

    private sealed record RawListeningEvent
    {
        public long TrackId { get; set; } = default;
        public long? ArtistId { get; set; } = null;
        public long? AlbumId { get; set; } = null;
        public long? GenreId { get; set; } = null;
        public DateTime PlayedAt { get; set; } = DateTime.MinValue;
        public bool WasSkipped { get; set; } = false;
        public long DurationPlayed { get; set; } = 0;
        public string Title { get; set; } = string.Empty;
        public string ArtistName { get; set; } = string.Empty;
        public string AlbumName { get; set; } = string.Empty;
        public string GenreName { get; set; } = string.Empty;

        public ListeningEventSample ToSample() => new(TrackId, ArtistId, AlbumId, GenreId, PlayedAt, WasSkipped, DurationPlayed, GenreName);
    }
}