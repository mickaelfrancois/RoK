using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Rok.Application.Features.ListeningEvents;

namespace Rok.ViewModels.Common;

/// <summary>
/// Presentation model of a listening statistics panel (album or artist page):
/// formatted stat values, monthly sparkline bars and listening progression.
/// </summary>
public partial class ListeningStatsViewModel : ObservableObject
{
    private const double MaxBarHeight = 40;
    private const double MinVisibleBarHeight = 2;

    [ObservableProperty]
    public partial bool ShowStats { get; set; }

    [ObservableProperty]
    public partial bool ShowNeverListened { get; set; }

    [ObservableProperty]
    public partial bool ShowProgression { get; set; }

    [ObservableProperty]
    public partial string ListenCountValue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsListenCountSingular { get; set; }

    [ObservableProperty]
    public partial string DurationValue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SinceValue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PeakHourValue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int ListenedItemCount { get; set; }

    [ObservableProperty]
    public partial int TotalItemCount { get; set; }

    [ObservableProperty]
    public partial string ProgressionLabel { get; set; } = string.Empty;

    public ObservableCollection<MonthlyBarViewModel> MonthlyBars { get; } = [];

    private bool _isStatsLoaded;
    private int _completedListenCount;
    private int _listenedItemCount;

    public void SetStats(ListeningStatsDto stats)
    {
        _isStatsLoaded = true;
        _completedListenCount = stats.CompletedListenCount;

        SetListenCount(stats.CompletedListenCount);
        DurationValue = FormatDuration(stats.TotalDurationPlayedSeconds);
        SinceValue = stats.FirstListenedAt?.ToLocalTime().ToString("MMMM yyyy", CultureInfo.CurrentCulture) ?? string.Empty;
        PeakHourValue = stats.PeakHourRange;

        UpdateMonthlyBars(stats.MonthlyListens);
        UpdateVisibility();
    }

    /// <summary>
    /// Replaces the displayed listen count (e.g. full album plays instead of track plays).
    /// </summary>
    public void SetListenCount(int count)
    {
        ListenCountValue = count.ToString(CultureInfo.CurrentCulture);
        IsListenCountSingular = IsSingular(count, CultureInfo.CurrentUICulture);
    }

    public void SetProgression(int listenedItemCount, int totalItemCount)
    {
        // The bound ProgressBar clamps Value to Maximum, so Maximum must grow first.
        TotalItemCount = totalItemCount;
        ListenedItemCount = listenedItemCount;
        ProgressionLabel = $"{listenedItemCount}/{totalItemCount}";
        ShowProgression = totalItemCount > 0;

        _listenedItemCount = listenedItemCount;
        UpdateVisibility();
    }

    /// <summary>
    /// Number of times every track of an album has been played: the minimum, over all tracks,
    /// of the plays of each track, a track play being the highest of its legacy counter and
    /// its number of completed listening events. Zero for an album without track.
    /// </summary>
    public static int ComputeFullAlbumPlayCount(IEnumerable<(long TrackId, int LegacyListenCount)> tracks, IReadOnlyDictionary<long, int> completedListenCountByTrackId)
    {
        int? minimum = null;

        foreach ((long trackId, int legacyListenCount) in tracks)
        {
            int completedCount = completedListenCountByTrackId.TryGetValue(trackId, out int count) ? count : 0;
            int trackPlays = Math.Max(legacyListenCount, completedCount);

            minimum = minimum is null ? trackPlays : Math.Min(minimum.Value, trackPlays);
        }

        return minimum ?? 0;
    }

    /// <summary>
    /// Whether a count takes the singular form: French uses it for 0 and 1, other languages for 1 only.
    /// </summary>
    public static bool IsSingular(int count, CultureInfo culture)
    {
        if (culture.TwoLetterISOLanguageName == "fr")
            return count is 0 or 1;

        return count == 1;
    }

    private void UpdateVisibility()
    {
        bool isNeverListened = _completedListenCount == 0 && _listenedItemCount == 0;

        ShowNeverListened = _isStatsLoaded && isNeverListened;
        ShowStats = _isStatsLoaded && !isNeverListened;
    }

    private void UpdateMonthlyBars(List<MonthlyListenCountDto> monthlyListens)
    {
        MonthlyBars.Clear();

        int maxCount = monthlyListens.Count > 0 ? monthlyListens.Max(m => m.Count) : 0;

        foreach (MonthlyListenCountDto month in monthlyListens)
        {
            double height = month.Count > 0
                ? Math.Max(MinVisibleBarHeight, MaxBarHeight * month.Count / maxCount)
                : MinVisibleBarHeight;

            string monthName = new DateTime(month.Year, month.Month, 1).ToString("MMMM yyyy", CultureInfo.CurrentCulture);

            MonthlyBars.Add(new MonthlyBarViewModel
            {
                Height = height,
                Tooltip = $"{monthName} : {month.Count}"
            });
        }
    }

    private static string FormatDuration(long totalSeconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(totalSeconds);

        if (time.TotalHours >= 1)
            return $"{(int)time.TotalHours} h {time.Minutes:D2} min";

        return $"{time.Minutes} min";
    }
}

/// <summary>
/// One bar of the monthly listens sparkline.
/// </summary>
public class MonthlyBarViewModel
{
    public double Height { get; init; }

    public string Tooltip { get; init; } = string.Empty;
}