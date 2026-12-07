namespace Rok.Application.Features.Insights;

/// <summary>
/// A listening event reduced to the fields the listening metrics need. <see cref="PlayedAtLocal"/> is in local time.
/// </summary>
public sealed record ListeningEventSample(
    long TrackId,
    long? ArtistId,
    long? AlbumId,
    long? GenreId,
    DateTime PlayedAtLocal,
    bool WasSkipped,
    long DurationPlayed,
    string GenreName);

/// <summary>
/// The aggregated figures the listening profile and the badges are computed from.
/// </summary>
public sealed record ListeningMetrics(double SkipRate, double ReplayRate, int ArtistsPlayed, int LongSessionCount, int GlobalPeakHour);

/// <summary>
/// A run of listening events separated by gaps of at most thirty minutes.
/// </summary>
public sealed class ListeningSession
{
    private readonly List<ListeningEventSample> _events = [];

    public DateTime StartedAt => _events[0].PlayedAtLocal;
    public DateTime LastPlayedAt => _events[^1].PlayedAtLocal;
    public bool IsLong => _events.Count >= 5;
    public int TrackCount => _events.Count;
    public long TotalDurationSeconds => _events.Where(e => !e.WasSkipped).Sum(e => e.DurationPlayed);
    public string DominantGenre => _events
        .Where(e => !string.IsNullOrEmpty(e.GenreName))
        .GroupBy(e => e.GenreName)
        .OrderByDescending(g => g.Count())
        .FirstOrDefault()?.Key ?? string.Empty;

    public void Add(ListeningEventSample e) => _events.Add(e);
    public bool ContainsTrack(long trackId) => _events.Any(e => e.TrackId == trackId);
    public bool ContainsAlbum(long albumId) => _events.Any(e => e.AlbumId == albumId);
    public bool ContainsGenre(long genreId) => _events.Any(e => e.GenreId == genreId);
}

/// <summary>
/// Pure listening metrics (sessions, rates, peak hour, badges, profile) shared by the monthly insights and the yearly recap.
/// </summary>
public static class ListeningMetricsCalculator
{
    private const int DiversityMaxPerMonth = 50;
    private const int LongSessionMaxPerMonth = 20;

    public static List<ListeningSession> DetectSessions(IReadOnlyList<ListeningEventSample> events)
    {
        List<ListeningSession> sessions = [];
        ListeningSession? current = null;

        foreach (ListeningEventSample e in events)
        {
            if (current is null || (e.PlayedAtLocal - current.LastPlayedAt).TotalSeconds > 1800)
            {
                current = new ListeningSession();
                sessions.Add(current);
            }

            current.Add(e);
        }

        return sessions;
    }

    public static double SkipRate(IReadOnlyList<ListeningEventSample> events)
    {
        if (events.Count == 0) return 0;
        return (double)events.Count(e => e.WasSkipped) / events.Count * 100;
    }

    public static double ReplayRate(IReadOnlyList<ListeningEventSample> events)
    {
        if (events.Count == 0) return 0;
        int replayCount = 0;
        for (int i = 1; i < events.Count; i++)
        {
            ListeningEventSample current = events[i];
            for (int j = i - 1; j >= 0; j--)
            {
                ListeningEventSample previous = events[j];
                if ((current.PlayedAtLocal - previous.PlayedAtLocal).TotalHours > 2) break;
                if (previous.TrackId == current.TrackId)
                {
                    replayCount++;
                    break;
                }
            }
        }

        return (double)replayCount / events.Count * 100;
    }

    public static int GlobalPeakHour(IReadOnlyList<ListeningEventSample> events)
    {
        if (events.Count == 0) return -1;
        return events
            .GroupBy(e => e.PlayedAtLocal.Hour)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .First().Key;
    }

    public static double FidelityRate(IReadOnlyList<ListeningEventSample> events)
    {
        if (events.Count == 0) return 0;
        List<IGrouping<long, ListeningEventSample>> trackGroups = events.GroupBy(e => e.TrackId).ToList();
        if (trackGroups.Count == 0) return 0;
        int tracksPlayedMoreThan3Times = trackGroups.Count(g => g.Count() > 3);
        return (double)tracksPlayedMoreThan3Times / trackGroups.Count * 100;
    }

    public static List<BadgeDto> ComputeBadges(ListeningMetrics metrics, double fidelityRate)
    {
        List<BadgeDto> badges = [];

        if (GetSkipBadge(metrics.SkipRate) is { } skipBadge) badges.Add(skipBadge);
        if (GetReplayBadge(metrics.ReplayRate) is { } replayBadge) badges.Add(replayBadge);
        if (GetDiversityBadge(metrics.ArtistsPlayed) is { } diversityBadge) badges.Add(diversityBadge);
        if (GetLongSessionBadge(metrics.LongSessionCount) is { } sessionBadge) badges.Add(sessionBadge);
        if (GetPeakHourBadge(metrics.GlobalPeakHour) is { } peakBadge) badges.Add(peakBadge);
        if (GetFidelityBadge(fidelityRate) is { } fidelityBadge) badges.Add(fidelityBadge);

        return badges;
    }

    /// <summary>
    /// Picks the listening profile. The diversity and long-session ceilings are calibrated for one month and scale
    /// linearly with <paramref name="periodMonths"/> (1 for a month, 12 for a year).
    /// </summary>
    public static ListeningProfile ComputeProfile(ListeningMetrics metrics, double periodMonths = 1)
    {
        double diversiteMax = DiversityMaxPerMonth * periodMonths;
        double longSessionMax = LongSessionMaxPerMonth * periodMonths;

        double skipRateNorm = metrics.SkipRate / 100.0;
        double replayRateNorm = metrics.ReplayRate / 100.0;
        double diversiteNorm = Math.Min(metrics.ArtistsPlayed / diversiteMax, 1.0);
        double longSessionNorm = Math.Min(metrics.LongSessionCount / longSessionMax, 1.0);

        double peakHourNorm;
        if (metrics.GlobalPeakHour < 0)
            peakHourNorm = 0.0;
        else if (metrics.GlobalPeakHour >= 21 || metrics.GlobalPeakHour <= 2)
            peakHourNorm = 1.0;
        else if (metrics.GlobalPeakHour >= 18)
            peakHourNorm = 0.5;
        else
            peakHourNorm = 0.0;

        double scoreExplorateur = (0.6 * diversiteNorm) + (0.2 * (1 - replayRateNorm)) + (0.2 * (1 - skipRateNorm));
        double scoreFidele = (0.5 * replayRateNorm) + (0.3 * longSessionNorm) + (0.2 * (1 - skipRateNorm));
        double scoreNocturne = peakHourNorm;
        double scoreFocus = (0.5 * longSessionNorm) + (0.3 * (1 - skipRateNorm)) + (0.2 * (1 - diversiteNorm));
        double scoreZappeur = (0.6 * skipRateNorm) + (0.2 * (1 - longSessionNorm)) + (0.2 * (1 - replayRateNorm));

        Dictionary<ListeningProfile, double> scores = new()
        {
            { ListeningProfile.CuriousExplorer, scoreExplorateur },
            { ListeningProfile.FaithfulIntense, scoreFidele },
            { ListeningProfile.NightOwl, scoreNocturne },
            { ListeningProfile.FocusMode, scoreFocus },
            { ListeningProfile.ChannelSurfer, scoreZappeur }
        };

        return scores.MaxBy(x => x.Value).Key;
    }

    private static BadgeDto? GetSkipBadge(double skipRate)
    {
        if (skipRate < 5) return new BadgeDto(Badge.SmoothListener, "🎵");
        if (skipRate < 10) return new BadgeDto(Badge.LowSkip, "✅");
        if (skipRate > 50) return new BadgeDto(Badge.HyperZapper, "⚡⚡");
        if (skipRate > 30) return new BadgeDto(Badge.Zapper, "⚡");
        return null;
    }

    private static BadgeDto? GetReplayBadge(double replayRate)
    {
        if (replayRate > 25) return new BadgeDto(Badge.Obsessed, "🔁");
        if (replayRate > 15) return new BadgeDto(Badge.ReplayLover, "❤️");
        if (replayRate < 5) return new BadgeDto(Badge.FreshSeeker, "🌱");
        return null;
    }

    private static BadgeDto? GetDiversityBadge(int artistsPlayed)
    {
        if (artistsPlayed > 30) return new BadgeDto(Badge.Explorer, "🧭");
        if (artistsPlayed > 20) return new BadgeDto(Badge.Curious, "🔍");
        if (artistsPlayed < 5) return new BadgeDto(Badge.UltraFocus, "🎯");
        if (artistsPlayed < 10) return new BadgeDto(Badge.RestrictedCircle, "🔒");
        return null;
    }

    private static BadgeDto? GetLongSessionBadge(int longSessionCount)
    {
        if (longSessionCount > 15) return new BadgeDto(Badge.DeepListener, "🎧");
        if (longSessionCount > 10) return new BadgeDto(Badge.LongPlayer, "⏳");
        if (longSessionCount < 3) return new BadgeDto(Badge.ShortSessions, "💫");
        return null;
    }

    // NightOwl takes priority over Nocturne for 0h-3h
    private static BadgeDto? GetPeakHourBadge(int globalPeakHour)
    {
        if (globalPeakHour < 0) return null;
        if (globalPeakHour <= 3) return new BadgeDto(Badge.NightOwl, "🦉");
        if (globalPeakHour >= 21) return new BadgeDto(Badge.Nocturne, "🌙");
        if (globalPeakHour >= 6 && globalPeakHour <= 10) return new BadgeDto(Badge.EarlyBird, "🌅");
        if (globalPeakHour >= 17 && globalPeakHour <= 20) return new BadgeDto(Badge.Afterwork, "🌆");
        return null;
    }

    private static BadgeDto? GetFidelityBadge(double fidelityRate)
    {
        if (fidelityRate > 35) return new BadgeDto(Badge.UltraLoyal, "💎");
        if (fidelityRate > 20) return new BadgeDto(Badge.Loyal, "🏅");
        if (fidelityRate < 10) return new BadgeDto(Badge.Eclectic, "🌈");
        return null;
    }
}