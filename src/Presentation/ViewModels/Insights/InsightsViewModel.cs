using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.Insights;
using Rok.Application.Features.Insights.Requests;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces.Pictures;
using Rok.ViewModels.Recap;

namespace Rok.ViewModels.Insights;

public partial class InsightsViewModel(
    IMediator mediator,
    IResourceService resourceLoader,
    NavigationService navigationService,
    TimeProvider timeProvider,
    IAlbumPictureService pictureService,
    ILogger<InsightsViewModel> logger) : ObservableObject
{
    private const int MinimumDataThreshold = 10;
    private const int PanelCoverCount = 4;
    private static readonly string[] _dayLabels = Enumerable.Range(1, 7)
        .Select(i => CultureInfo.CurrentUICulture.DateTimeFormat.AbbreviatedDayNames[i % 7])
        .ToArray();

    public bool IsLoading { get; private set; } = true;
    public bool HasData { get; private set; }
    public bool IsEmpty => !IsLoading && !HasData;

    public InsightsDto Insights { get; private set; } = new InsightsDto();

    /// <summary>The frozen recap years the picker offers, newest first. The year of the recap panel is left out.</summary>
    public IReadOnlyList<int> RecapYears { get; private set; } = [];

    public int? SelectedRecapYear { get; set; }

    /// <summary>True when at least one frozen year can be picked.</summary>
    public bool HasRecap => RecapYears.Count > 0;

    /// <summary>True in December and January when the recap of the highlighted year is available: the panel replaces the discreet picker.</summary>
    public bool HasRecapPanel { get; private set; }

    /// <summary>True outside the panel season when a frozen year exists: the discreet picker next to the title.</summary>
    public bool ShowRecapPicker => HasRecap && !HasRecapPanel;

    public int RecapPanelYear { get; private set; }

    public string RecapPanelKicker { get; private set; } = string.Empty;

    public string RecapPanelTitle { get; private set; } = string.Empty;

    public string RecapPanelBody { get; private set; } = string.Empty;

    public IReadOnlyList<RecapCoverViewModel> RecapPanelCovers { get; private set; } = [];

    public IReadOnlyList<HeatmapRowViewModel> HeatmapRows { get; private set; } = new List<HeatmapRowViewModel>();

    public ListeningProfileCardViewModel ListeningProfileCard { get; private set; } = BuildProfileCard(new InsightsDto(), resourceLoader);

    public IReadOnlyList<BadgeViewModel> Badges { get; private set; } = new List<BadgeViewModel>();

    public SessionStatsViewModel SessionStats { get; private set; } = new SessionStatsViewModel(
        MaxDurationText: string.Empty,
        AvgTracksText: string.Empty,
        NocturnalText: string.Empty,
        MostCommonStartHourText: string.Empty,
        MostIntenseSessionText: string.Empty,
        MostActiveDayText: string.Empty
    );

    public IReadOnlyList<HourLabelViewModel> HourAxisLabels { get; } = Enumerable.Range(0, 24)
        .Select(h => new HourLabelViewModel(h % 4 == 0 ? $"{h}h" : string.Empty))
        .ToList();

    public string SessionDiffText =>
        Insights.DifferenceSessionCount >= 0
            ? $" (+{Insights.DifferenceSessionCount})"
            : $" ({Insights.DifferenceSessionCount})";

    public string PlayDurationDiffText =>
        Insights.DifferencePlayDuration >= 0
            ? $" (+{FormatSeconds(Insights.DifferencePlayDuration)})"
            : $" (-{FormatSeconds(Insights.DifferencePlayDuration)})";

    public string TracksPlayedDiffText =>
        Insights.DifferenceTracksPlayed >= 0
            ? $" (+{Insights.DifferenceTracksPlayed})"
            : $" ({Insights.DifferenceTracksPlayed})";

    public string ArtistsPlayedDiffText =>
        Insights.DifferenceArtistsPlayed >= 0
            ? $" (+{Insights.DifferenceArtistsPlayed})"
            : $" ({Insights.DifferenceArtistsPlayed})";

    public string AlbumsPlayedDiffText =>
        Insights.DifferenceAlbumsPlayed >= 0
            ? $" (+{Insights.DifferenceAlbumsPlayed})"
            : $" ({Insights.DifferenceAlbumsPlayed})";

    public string GenresPlayedDiffText =>
        Insights.DifferenceGenresPlayed >= 0
            ? $" (+{Insights.DifferenceGenresPlayed})"
            : $" ({Insights.DifferenceGenresPlayed})";


    public async Task LoadDataAsync()
    {
        IsLoading = true;
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsEmpty));

        await LoadRecapYearsAsync();

        Insights = await mediator.Send(new GetInsightsRequest() { Month = DateTime.UtcNow });
        HeatmapRows = BuildHeatmapRows(Insights.HeatmapCells);
        ListeningProfileCard = BuildProfileCard(Insights, resourceLoader);
        Badges = BuildBadgeViewModels(Insights.Badges);
        SessionStats = BuildSessionStats(Insights.SessionStats, resourceLoader);

        HasData = Insights.TracksPlayed > MinimumDataThreshold;
        IsLoading = false;

        OnPropertyChanged(nameof(Insights));
        OnPropertyChanged(nameof(HeatmapRows));
        OnPropertyChanged(nameof(ListeningProfileCard));
        OnPropertyChanged(nameof(Badges));
        OnPropertyChanged(nameof(SessionStats));
        OnPropertyChanged(nameof(HasData));
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void OpenRecap()
    {
        if (SelectedRecapYear is { } year)
            navigationService.NavigateToYearRecap(year);
    }

    [RelayCommand]
    private void OpenRecapPanel()
    {
        if (HasRecapPanel)
            navigationService.NavigateToYearRecap(RecapPanelYear);
    }

    private async Task LoadRecapYearsAsync()
    {
        Result<IReadOnlyList<RecapYearDto>> result = await mediator.Send(new GetRecapYearsRequest());
        IReadOnlyList<RecapYearDto> years = result.IsSuccess ? result.Value : [];

        RecapHighlightWindow? window = RecapCalendar.GetHighlightWindow(timeProvider.GetLocalNow());
        bool panelAvailable = window is not null && years.Any(y => y.Year == window.Year && y.IsFinal == window.IsFinal);

        await LoadRecapPanelAsync(panelAvailable ? window : null);

        RecapYears = years
            .Where(y => y.IsFinal && !(HasRecapPanel && y.Year == RecapPanelYear))
            .Select(y => y.Year)
            .OrderByDescending(y => y)
            .ToList();
        SelectedRecapYear = SelectedRecapYear is { } kept && RecapYears.Contains(kept)
            ? kept
            : RecapYears.Count > 0 ? RecapYears[0] : null;

        OnPropertyChanged(nameof(RecapYears));
        OnPropertyChanged(nameof(SelectedRecapYear));
        OnPropertyChanged(nameof(HasRecap));
        OnPropertyChanged(nameof(ShowRecapPicker));
    }

    private async Task LoadRecapPanelAsync(RecapHighlightWindow? window)
    {
        HasRecapPanel = false;
        RecapPanelCovers = [];

        if (window is not null)
        {
            Result<YearRecapDto> recap = await mediator.Send(new GetYearRecapRequest(window.Year));

            if (recap.IsSuccess)
                await ApplyRecapPanelAsync(window, recap.Value);
        }

        OnPropertyChanged(nameof(HasRecapPanel));
        OnPropertyChanged(nameof(RecapPanelYear));
        OnPropertyChanged(nameof(RecapPanelKicker));
        OnPropertyChanged(nameof(RecapPanelTitle));
        OnPropertyChanged(nameof(RecapPanelBody));
        OnPropertyChanged(nameof(RecapPanelCovers));
    }

    private async Task ApplyRecapPanelAsync(RecapHighlightWindow window, YearRecapDto recap)
    {
        List<RecapCoverViewModel> covers = [];

        foreach (RecapRankedItemDto album in recap.TopAlbums.Where(a => a.AlbumId is not null).Take(PanelCoverCount))
            covers.Add(new RecapCoverViewModel(await RecapCoverFinder.FindAsync(mediator, pictureService, logger, album.AlbumId!.Value)));

        string kickerKey = window.IsFinal ? "Insights_RecapPanelKickerFinal" : "Insights_RecapPanelKickerPreview";
        string bodyKey = window.IsFinal ? "Insights_RecapPanelBodyFinal" : "Insights_RecapPanelBodyPreview";

        RecapPanelYear = window.Year;
        RecapPanelKicker = string.Format(CultureInfo.CurrentCulture, resourceLoader.GetString(kickerKey), window.Year).ToUpper(CultureInfo.CurrentCulture);
        RecapPanelTitle = string.Format(CultureInfo.CurrentCulture, resourceLoader.GetString("Insights_RecapPanelTitle"), window.Year);
        RecapPanelBody = string.Format(CultureInfo.CurrentCulture, resourceLoader.GetString(bodyKey), recap.Totals.Listens, recap.Totals.Artists);
        RecapPanelCovers = covers;
        HasRecapPanel = true;
    }

    private static IReadOnlyList<HeatmapRowViewModel> BuildHeatmapRows(IReadOnlyList<HeatmapCellDto> cells)
    {
        int maxCount = cells.Count > 0 ? cells.Max(c => c.Count) : 1;
        if (maxCount == 0) maxCount = 1;

        return Enumerable.Range(0, 7)
            .Select(day => new HeatmapRowViewModel(
                _dayLabels[day],
                Enumerable.Range(0, 24)
                    .Select(hour =>
                    {
                        int count = cells.FirstOrDefault(c => c.DayOfWeek == day && c.Hour == hour)?.Count ?? 0;
                        return new HeatmapCellViewModel(hour, count, (double)count / maxCount);
                    })
                    .ToList()
            ))
            .ToList();
    }

    private static ListeningProfileCardViewModel BuildProfileCard(InsightsDto insights, IResourceService resourceLoader)
    {
        return ListeningProfileTexts.BuildCard(
            insights.ListeningProfile,
            insights.SkipRate,
            insights.ReplayRate,
            $"{insights.ArtistsPlayed} " + resourceLoader.GetString("Insights_ArtistByMonth"),
            resourceLoader);
    }

    private IReadOnlyList<BadgeViewModel> BuildBadgeViewModels(IReadOnlyList<BadgeDto> badges)
    {
        return ListeningProfileTexts.BuildBadges(badges, resourceLoader);
    }

    private static SessionStatsViewModel BuildSessionStats(SessionStatsDto stats, IResourceService resourceLoader)
    {
        string maxDurationText = FormatSessionDuration(stats.MaxDurationSeconds);
        string avgTracksText = $"{stats.AverageTracksPerSession:F0}";
        string nocturnalText = $"{stats.NocturnalSessionPercentage:F0}%";
        string mostCommonStartHourText = stats.MostCommonStartHour >= 0
            ? $"{stats.MostCommonStartHour:D2}h – {(stats.MostCommonStartHour + 2) % 24:D2}h"
            : string.Empty;
        string mostIntenseSessionText = stats.MostIntenseSession is { } intense
            ? $"{FormatSessionDuration(intense.DurationSeconds)} · {intense.TrackCount} {resourceLoader.GetString("Insights_Sessions_TracksUnit")} · {intense.DominantGenre}"
            : string.Empty;

        string mostActiveDayText = string.Empty;
        if (stats.MostActiveDayOfWeek >= 0)
        {
            string dayName = CultureInfo.CurrentUICulture.DateTimeFormat.DayNames[(stats.MostActiveDayOfWeek + 1) % 7];
            string capitalizedDay = CultureInfo.CurrentUICulture.TextInfo.ToTitleCase(dayName);
            mostActiveDayText = $"{capitalizedDay} ({stats.MostActiveDaySessionCount} {resourceLoader.GetString("Insights_Sessions_SessionsUnit")})";
        }

        return new SessionStatsViewModel(
            MaxDurationText: maxDurationText,
            AvgTracksText: avgTracksText,
            NocturnalText: nocturnalText,
            MostCommonStartHourText: mostCommonStartHourText,
            MostIntenseSessionText: mostIntenseSessionText,
            MostActiveDayText: mostActiveDayText
        );
    }

    private static string FormatSessionDuration(long seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return t.TotalMinutes < 60
            ? $"{(int)t.TotalMinutes}min"
            : $"{(int)t.TotalHours}h{t.Minutes:D2}";
    }

    private static string FormatSeconds(double seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(Math.Abs(seconds));
        return $"{(int)t.TotalMinutes:D2}min.";
    }
}