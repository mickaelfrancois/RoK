using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Errors;
using Rok.Application.Features.Insights;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces.Pictures;
using Rok.ViewModels.Insights;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Rok.ViewModels.Recap;

/// <summary>Loads the recap of a year and exposes it as display models. Nothing is created until the user asks for the top playlist.</summary>
public partial class YearRecapViewModel(
    IMediator mediator,
    IMessenger messenger,
    IResourceService resources,
    IAlbumPictureService pictureService,
    NavigationService navigationService,
    ITitleCasingService titleCasing,
    ILogger<YearRecapViewModel> logger) : ObservableObject
{
    private const int TopCount = 5;
    private const double CalendarCellPitch = 16;
    private const int ListedDiscoveries = 10;
    private const int ListedNewItems = 5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsLoading { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool HasData { get; private set; }

    [ObservableProperty]
    public partial bool HasError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaylistButtonText))]
    public partial int Year { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsPreview { get; private set; }

    [ObservableProperty]
    public partial bool ShowComparison { get; private set; }

    [ObservableProperty]
    public partial string ComparisonCaption { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<RecapStatViewModel> Totals { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapRankItemViewModel> TopTracks { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapRankItemViewModel> TopArtists { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapRankItemViewModel> TopAlbums { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFeaturedAlbum))]
    public partial RecapRankItemViewModel? FeaturedAlbum { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RecapRankItemViewModel> OtherTopAlbums { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapGenreViewModel> TopGenres { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapMonthViewModel> Months { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> RaceMonthLabels { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapRaceRowViewModel> ArtistRace { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapCalendarRowViewModel> CalendarRows { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapCalendarMonthLabelViewModel> CalendarMonthLabels { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> Rhythms { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> Seasons { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> LibraryAdditions { get; private set; } = [];

    [ObservableProperty]
    public partial bool ShowDiscoveries { get; private set; }

    [ObservableProperty]
    public partial string NewArtistsHeader { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> NewArtists { get; private set; } = [];

    [ObservableProperty]
    public partial string NewAlbumsHeader { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> NewAlbums { get; private set; } = [];

    [ObservableProperty]
    public partial bool ShowLoyalty { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> FaithfulArtists { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RecapFactViewModel> ReturningArtists { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasNoReturningArtists { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RecapDecadeViewModel> Decades { get; private set; } = [];

    [ObservableProperty]
    public partial ListeningProfileCardViewModel ProfileCard { get; private set; } = ListeningProfileTexts.BuildCard(ListeningProfile.Unknown, 0, 0, string.Empty, new EmptyResources());

    [ObservableProperty]
    public partial IReadOnlyList<BadgeViewModel> Badges { get; private set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateTopPlaylistCommand))]
    public partial bool HasTopTracks { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateTopPlaylistCommand))]
    public partial bool IsCreatingPlaylist { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaylistButtonText))]
    public partial bool PlaylistExists { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlaylistStatus))]
    public partial string PlaylistStatus { get; private set; } = string.Empty;

    public bool IsEmpty => !IsLoading && !HasData;

    public bool HasFeaturedAlbum => FeaturedAlbum is not null;

    /// <summary>The label of the playlist button: create the playlist, or update it when it already exists.</summary>
    public string PlaylistButtonText => Format(PlaylistExists ? "Recap_UpdatePlaylistButton" : "Recap_CreatePlaylistButton", Year);

    public bool HasPlaylistStatus => PlaylistStatus.Length > 0;

    /// <summary>Loads the recap of a year. A year without a recap gives the empty state, never an exception.</summary>
    /// <param name="year">The recap year.</param>
    public async Task LoadAsync(int year)
    {
        IsLoading = true;
        HasData = false;
        HasError = false;
        Year = year;
        PlaylistExists = false;
        PlaylistStatus = string.Empty;

        Result<YearRecapDto> result = await mediator.Send(new GetYearRecapRequest(year));

        if (result.IsFailure)
        {
            HasError = !result.Errors.Any(e => e is NotFoundError);

            if (HasError)
                logger.LogError("Failed to load the recap of {Year}: {Error}", year, result.Errors.FirstOrDefault());

            IsLoading = false;
            return;
        }

        await ApplyAsync(result.Value);
        PlaylistExists = await TopPlaylistExistsAsync();

        HasData = true;
        IsLoading = false;

        messenger.Send(new YearRecapViewedMessage(result.Value.Year, result.Value.IsFinal));
    }

    private bool CanCreateTopPlaylist() => HasTopTracks && !IsCreatingPlaylist;

    [RelayCommand]
    private void OpenInsights() => navigationService.NavigateToInsights();

    private string TopPlaylistName() => string.Format(CultureInfo.CurrentCulture, resources.GetString("Recap_PlaylistName"), Year);

    private async Task<bool> TopPlaylistExistsAsync()
    {
        try
        {
            string name = TopPlaylistName().Trim();
            IEnumerable<PlaylistHeaderDto> playlists = await mediator.Send(new GetAllPlaylistsRequest { FilterType = PlaylistType.Classic });

            return playlists.Any(p => string.Equals(p.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to check whether the top playlist of {Year} exists", Year);
            return false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateTopPlaylist))]
    private async Task CreateTopPlaylistAsync()
    {
        IsCreatingPlaylist = true;

        try
        {
            string name = TopPlaylistName();
            Result<YearTopPlaylistResult> result = await mediator.Send(new CreateYearTopPlaylistRequest(Year, name));

            if (result.IsSuccess)
            {
                messenger.Send(new PlaylistUpdatedMessage(result.Value.PlaylistId, result.Value.WasUpdated ? ActionType.Update : ActionType.Add));
                PlaylistExists = true;
                PlaylistStatus = string.Format(CultureInfo.CurrentCulture, resources.GetString(result.Value.WasUpdated ? "Recap_PlaylistUpdated" : "Recap_PlaylistCreated"), name);

                return;
            }

            bool nothingLeft = result.Errors.Any(e => e is NotFoundError);
            PlaylistStatus = resources.GetString(nothingLeft ? "Recap_PlaylistEmpty" : "Recap_PlaylistFailed");
            logger.LogWarning("The top playlist of {Year} was not created: {Error}", Year, result.Errors.FirstOrDefault());
        }
        finally
        {
            IsCreatingPlaylist = false;
        }
    }

    private async Task ApplyAsync(YearRecapDto recap)
    {
        Dictionary<long, string?> covers = await LoadCoversAsync(recap);

        IsPreview = !recap.IsFinal;
        ShowComparison = recap.PreviousTotals is not null;
        ComparisonCaption = ShowComparison ? Format("Recap_ComparedTo", recap.Year - 1) : string.Empty;
        Title = recap.IsFinal
            ? Format("Recap_TitleFinal", recap.Year)
            : Format("Recap_TitlePreview", recap.Year, recap.PeriodEndLocal.AddDays(-1).ToString("d", CultureInfo.CurrentCulture));

        Totals = BuildTotals(recap);
        TopTracks = BuildRanked(recap.TopTracks, covers, null, titleCasing.Apply);
        TopArtists = BuildRanked(recap.TopArtists, covers, OpenArtist);
        TopAlbums = BuildRanked(recap.TopAlbums, covers, OpenAlbum, titleCasing.Apply);
        FeaturedAlbum = TopAlbums.Count > 0 ? TopAlbums[0] : null;
        OtherTopAlbums = TopAlbums.Skip(1).ToList();

        double totalMinutes = Math.Max(1, recap.Totals.Minutes);
        TopGenres = recap.TopGenres.Take(TopCount)
            .Select((g, index) =>
            {
                double percent = Math.Min(100, g.Minutes * 100 / totalMinutes);
                return new RecapGenreViewModel(index + 1, g.Name, $"{percent:F0}%", percent);
            })
            .ToList();

        BuildMonthsAndRace(recap);
        CalendarRows = BuildCalendar(recap.Year, recap.CalendarDays);
        CalendarMonthLabels = BuildCalendarMonthLabels(recap.Year);
        BuildRhythms(recap.Rhythms);
        BuildDiscoveries(recap);
        BuildLoyalty(recap);

        Decades = recap.Decades
            .Select(d => new RecapDecadeViewModel(
                d.Decade is { } decade ? $"{decade}s" : resources.GetString("Recap_DecadeUnknown"),
                $"{d.Percent:F0}%",
                d.Percent))
            .ToList();

        ProfileCard = ListeningProfileTexts.BuildCard(
            recap.Profile.Profile,
            recap.Profile.SkipRate,
            recap.Profile.ReplayRate,
            Format("Recap_ProfileDiversity", recap.Totals.Artists),
            resources);
        Badges = ListeningProfileTexts.BuildBadges(recap.Profile.Badges, resources);

        HasTopTracks = recap.TopTrackIds.Count > 0;
    }

    private async Task<Dictionary<long, string?>> LoadCoversAsync(YearRecapDto recap)
    {
        Dictionary<long, string?> covers = [];

        IEnumerable<long> albumIds = recap.TopTracks.Concat(recap.TopArtists).Concat(recap.TopAlbums)
            .Where(i => i.AlbumId is not null)
            .Select(i => i.AlbumId!.Value)
            .Distinct();

        foreach (long albumId in albumIds)
            covers[albumId] = await FindCoverAsync(albumId);

        return covers;
    }

    private Task<string?> FindCoverAsync(long albumId) => RecapCoverFinder.FindAsync(mediator, pictureService, logger, albumId);

    private List<RecapStatViewModel> BuildTotals(YearRecapDto recap)
    {
        RecapTotalsDto totals = recap.Totals;
        RecapTotalsDto? previous = recap.PreviousTotals;
        bool full = previous is not null && !recap.PreviousTotalsIsPartial;

        return
        [
            new RecapStatViewModel(resources.GetString("Recap_StatMinutes"), FormatMinutes(totals.Minutes),
                previous is null ? string.Empty : SignedMinutes(totals.Minutes - previous.Minutes), "\uE916"),
            new RecapStatViewModel(resources.GetString("Recap_StatListens"), totals.Listens.ToString(CultureInfo.CurrentCulture),
                previous is null ? string.Empty : Signed(totals.Listens - previous.Listens), "\uE768"),
            new RecapStatViewModel(resources.GetString("Recap_StatTracks"), totals.Tracks.ToString(CultureInfo.CurrentCulture),
                full ? Signed(totals.Tracks - previous!.Tracks) : string.Empty, "\uE8D6"),
            new RecapStatViewModel(resources.GetString("Recap_StatArtists"), totals.Artists.ToString(CultureInfo.CurrentCulture),
                full ? Signed(totals.Artists - previous!.Artists) : string.Empty, "\uE716"),
            new RecapStatViewModel(resources.GetString("Recap_StatAlbums"), totals.Albums.ToString(CultureInfo.CurrentCulture),
                full ? Signed(totals.Albums - previous!.Albums) : string.Empty, "\uE93C"),
            new RecapStatViewModel(resources.GetString("Recap_StatGenres"), totals.Genres.ToString(CultureInfo.CurrentCulture),
                full ? Signed(totals.Genres - previous!.Genres) : string.Empty, "\uE8EC"),
            new RecapStatViewModel(resources.GetString("Recap_StatActiveDays"), totals.ActiveDays.ToString(CultureInfo.CurrentCulture),
                full ? Signed(totals.ActiveDays - previous!.ActiveDays) : string.Empty, "\uE787")
        ];
    }

    private List<RecapRankItemViewModel> BuildRanked(IReadOnlyList<RecapRankedItemDto> items, Dictionary<long, string?> covers, Func<long, IRelayCommand>? open, Func<string, string>? transformName = null)
    {
        return items.Take(TopCount)
            .Select((item, index) => new RecapRankItemViewModel(
                index + 1,
                transformName is null ? item.Name : transformName(item.Name),
                item.Subtitle,
                Format("Recap_ListensFormat", item.Listens),
                item.AlbumId is { } albumId && covers.TryGetValue(albumId, out string? cover) ? cover : null)
            {
                OpenCommand = open?.Invoke(item.Id)
            })
            .ToList();
    }

    private IRelayCommand OpenArtist(long artistId)
        => new RelayCommand(() => navigationService.NavigateToArtist(artistId), () => artistId > 0);

    private IRelayCommand OpenAlbum(long albumId)
        => new RelayCommand(() => navigationService.NavigateToAlbum(albumId), () => albumId > 0);

    private void BuildMonthsAndRace(YearRecapDto recap)
    {
        DateTimeFormatInfo format = CultureInfo.CurrentCulture.DateTimeFormat;
        int maxListens = Math.Max(1, recap.Months.Select(m => m.Listens).DefaultIfEmpty(0).Max());

        Months = recap.Months
            .OrderBy(m => m.Month)
            .Select(m => new RecapMonthViewModel(
                format.GetMonthName(Math.Clamp(m.Month, 1, 12)),
                Format("Recap_ListensFormat", m.Listens),
                m.TopArtist is { } top ? Format("Recap_MonthTopArtistFormat", top.Name, top.Listens) : string.Empty,
                (double)m.Listens / maxListens,
                m.Listens == 0)
            {
                OpenTopArtistCommand = m.TopArtist is { } topArtist ? OpenArtist(topArtist.Id) : null
            })
            .ToList();

        RaceMonthLabels = Enumerable.Range(1, 12).Select(m => format.GetAbbreviatedMonthName(m)).ToList();

        List<RecapArtistRaceDto> race = recap.ArtistRace.Take(TopCount).ToList();
        int maxMonthListens = Math.Max(1, race.SelectMany(a => a.MonthlyListens).DefaultIfEmpty(0).Max());

        ArtistRace = race
            .Select(artist => new RecapRaceRowViewModel(
                artist.Name,
                Format("Recap_ListensFormat", artist.MonthlyListens.Sum()),
                artist.MonthlyListens
                    .Select((listens, index) => new RecapRaceCellViewModel(
                        listens > 0 ? listens.ToString(CultureInfo.CurrentCulture) : "·",
                        listens == 0 ? 0 : Math.Max(0.15, (double)listens / maxMonthListens),
                        $"{format.GetMonthName(index + 1)} · {Format("Recap_ListensFormat", listens)}"))
                    .ToList())
            {
                OpenCommand = OpenArtist(artist.ArtistId)
            })
            .ToList();
    }

    private static int WeeksInGrid(int year)
    {
        int offset = ((int)new DateOnly(year, 1, 1).DayOfWeek + 6) % 7;
        int daysInYear = DateTime.IsLeapYear(year) ? 366 : 365;

        return (offset + daysInYear + 6) / 7;
    }

    private static List<RecapCalendarMonthLabelViewModel> BuildCalendarMonthLabels(int year)
    {
        DateOnly firstDay = new(year, 1, 1);
        int offset = ((int)firstDay.DayOfWeek + 6) % 7;
        DateTimeFormatInfo format = CultureInfo.CurrentCulture.DateTimeFormat;

        int WeekOf(DateOnly date) => (date.DayNumber - firstDay.DayNumber + offset) / 7;

        return Enumerable.Range(1, 12)
            .Select(month =>
            {
                int startWeek = WeekOf(new DateOnly(year, month, 1));
                int endWeek = month == 12 ? WeeksInGrid(year) : WeekOf(new DateOnly(year, month + 1, 1));
                return new RecapCalendarMonthLabelViewModel(format.GetAbbreviatedMonthName(month), (endWeek - startWeek) * CalendarCellPitch);
            })
            .ToList();
    }

    private static List<RecapCalendarRowViewModel> BuildCalendar(int year, IReadOnlyList<RecapCalendarDayDto> days)
    {
        Dictionary<DateOnly, int> listensByDay = days
            .GroupBy(d => d.Date)
            .ToDictionary(g => g.Key, g => g.Sum(d => d.Listens));

        int maxListens = Math.Max(1, listensByDay.Values.DefaultIfEmpty(0).Max());
        DateOnly firstDay = new(year, 1, 1);
        int offset = ((int)firstDay.DayOfWeek + 6) % 7;
        int daysInYear = DateTime.IsLeapYear(year) ? 366 : 365;
        string[] dayNames = Enumerable.Range(1, 7)
            .Select(i => CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames[i % 7])
            .ToArray();

        List<RecapCalendarRowViewModel> rows = [];

        for (int row = 0; row < 7; row++)
        {
            List<RecapCalendarCellViewModel> cells = [];

            for (int week = 0; week < WeeksInGrid(year); week++)
            {
                int dayIndex = week * 7 + row - offset;

                if (dayIndex < 0 || dayIndex >= daysInYear)
                {
                    cells.Add(new RecapCalendarCellViewModel(false, 0, null));
                    continue;
                }

                DateOnly date = firstDay.AddDays(dayIndex);
                int listens = listensByDay.GetValueOrDefault(date);
                double intensity = listens == 0 ? 0 : Math.Max(0.2, (double)listens / maxListens);
                cells.Add(new RecapCalendarCellViewModel(true, intensity, $"{date.ToString("d", CultureInfo.CurrentCulture)} · {listens}"));
            }

            rows.Add(new RecapCalendarRowViewModel(dayNames[row], cells));
        }

        return rows;
    }

    private void BuildRhythms(RecapRhythmsDto rhythms)
    {
        List<RecapFactViewModel> facts = [];

        if (rhythms.PeakHour >= 0)
            facts.Add(new RecapFactViewModel(resources.GetString("Recap_RhythmPeakHour"), $"{rhythms.PeakHour:D2}h – {(rhythms.PeakHour + 1) % 24:D2}h"));

        if (rhythms.PeakDayOfWeek is { } dayOfWeek)
            facts.Add(new RecapFactViewModel(resources.GetString("Recap_RhythmPeakDay"), CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(dayOfWeek)));

        if (rhythms.LongestStreakDays > 0)
            facts.Add(new RecapFactViewModel(resources.GetString("Recap_RhythmStreak"), Format("Recap_DaysFormat", rhythms.LongestStreakDays)));

        if (rhythms.RecordDay is { } record)
            facts.Add(new RecapFactViewModel(
                resources.GetString("Recap_RhythmRecordDay"),
                $"{record.Date.ToString("d", CultureInfo.CurrentCulture)} · {Format("Recap_ListensFormat", record.Listens)}"));

        if (rhythms.FirstListen is { } first)
            facts.Add(new RecapFactViewModel(resources.GetString("Recap_RhythmFirstListen"), Moment(first)));

        if (rhythms.LastListen is { } last)
            facts.Add(new RecapFactViewModel(resources.GetString("Recap_RhythmLastListen"), Moment(last)));

        Rhythms = facts;
        Seasons = rhythms.Seasons
            .Select(s => new RecapFactViewModel(resources.GetString("Recap_Season" + s.Season), Format("Recap_ListensFormat", s.Listens)))
            .ToList();
    }

    private string Moment(RecapMomentDto moment)
        => $"{titleCasing.Apply(moment.Title)} · {moment.ArtistName} · {moment.PlayedAtLocal.ToString("d", CultureInfo.CurrentCulture)}";

    private void BuildDiscoveries(YearRecapDto recap)
    {
        RecapDiscoveriesDto discoveries = recap.Discoveries;

        List<RecapFactViewModel> additions =
        [
            new RecapFactViewModel(resources.GetString("Recap_AddedTracks"), discoveries.AddedTracks.ToString(CultureInfo.CurrentCulture)),
            new RecapFactViewModel(resources.GetString("Recap_AddedAlbums"), discoveries.AddedAlbums.ToString(CultureInfo.CurrentCulture))
        ];
        AddFactWhenKnown(additions, "Recap_AddedArtists", discoveries.AddedArtists);
        AddFactWhenKnown(additions, "Recap_AddedGenres", discoveries.AddedGenres);
        AddFactWhenKnown(additions, "Recap_CreatedPlaylists", discoveries.CreatedPlaylists);
        LibraryAdditions = additions;

        ShowDiscoveries = discoveries.NewArtists is not null || discoveries.NewAlbums is not null;
        NewArtistsHeader = Format("Recap_NewArtistsHeader", discoveries.NewArtistCount);
        NewAlbumsHeader = Format("Recap_NewAlbumsHeader", discoveries.NewAlbumCount);
        NewArtists = ToFacts(discoveries.NewArtists, OpenArtist, null);
        NewAlbums = ToFacts(discoveries.NewAlbums, OpenAlbum, titleCasing.Apply);
    }

    private void AddFactWhenKnown(List<RecapFactViewModel> facts, string labelKey, int? value)
    {
        if (value is null)
        {
            return;
        }

        facts.Add(new RecapFactViewModel(resources.GetString(labelKey), value.Value.ToString(CultureInfo.CurrentCulture)));
    }

    private List<RecapFactViewModel> ToFacts(IReadOnlyList<RecapRankedItemDto>? items, Func<long, IRelayCommand> open, Func<string?, string>? casing)
    {
        return (items ?? [])
            .Take(ListedNewItems)
            .Select(i => new RecapFactViewModel(casing is null ? i.Name : casing(i.Name),Format("Recap_ListensFormat", i.Listens)) { OpenCommand = open(i.Id) })
            .ToList();
    }

    private void BuildLoyalty(YearRecapDto recap)
    {
        RecapLoyaltyDto? loyalty = recap.Loyalty;

        ShowLoyalty = loyalty is not null;
        FaithfulArtists = (loyalty?.Faithful ?? [])
            .Take(ListedDiscoveries)
            .Select(a => new RecapFactViewModel(a.Name, Format("Recap_ConsecutiveYears", a.ConsecutiveYears)) { OpenCommand = OpenArtist(a.ArtistId) })
            .ToList();
        ReturningArtists = (loyalty?.Returning ?? [])
            .Take(ListedDiscoveries)
            .Select(a => new RecapFactViewModel(a.Name, Format("Recap_LastSeenYear", a.LastSeenYear)) { OpenCommand = OpenArtist(a.ArtistId) })
            .ToList();
        HasNoReturningArtists = loyalty is not null && loyalty.Returning.Count == 0;
    }

    private string Format(string key, params object[] args)
        => string.Format(CultureInfo.CurrentCulture, resources.GetString(key), args);

    private static string Signed(int value)
        => value >= 0 ? $"+{value}" : value.ToString(CultureInfo.CurrentCulture);

    private static string SignedMinutes(long minutes)
        => minutes >= 0 ? $"+{FormatMinutes(minutes)}" : $"-{FormatMinutes(-minutes)}";

    private static string FormatMinutes(long minutes)
        => minutes < 60 ? $"{minutes}min" : $"{minutes / 60}h{minutes % 60:D2}";

    private sealed class EmptyResources : IResourceService
    {
        public string GetString(string resourceKey) => string.Empty;
    }
}