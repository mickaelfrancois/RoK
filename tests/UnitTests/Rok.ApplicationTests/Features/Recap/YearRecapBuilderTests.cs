using Rok.Application.Features.Insights;
using Rok.Application.Features.Recap;

namespace Rok.ApplicationTests.Features.Recap;

public class YearRecapBuilderTests
{
    private static readonly DateTime Start2026 = new(2026, 1, 1);
    private static readonly DateTime End2026 = new(2027, 1, 1);

    private static RecapListeningEvent Event(
        long trackId,
        DateTime playedAtLocal,
        long? artistId = 1,
        long? albumId = 1,
        long? genreId = 1,
        int? albumYear = 1995,
        long duration = 180,
        bool skipped = false)
        => new(
            new ListeningEventSample(trackId, artistId, albumId, genreId, playedAtLocal, skipped, duration, genreId is null ? string.Empty : $"Genre {genreId}"),
            $"Track {trackId}",
            artistId is null ? string.Empty : $"Artist {artistId}",
            albumId is null ? string.Empty : $"Album {albumId}",
            albumYear,
            artistId);

    private static YearRecapSource Source(
        IEnumerable<RecapListeningEvent> events,
        YearRecapDto? previous = null,
        IReadOnlyList<YearRecapDto>? older = null,
        Dictionary<long, DateTime>? firstByArtist = null,
        Dictionary<long, DateTime>? firstByAlbum = null,
        int addedTracks = 0,
        int addedAlbums = 0,
        int addedArtists = 0,
        int addedGenres = 0,
        int createdPlaylists = 0)
        => new(
            events.ToList(),
            firstByArtist ?? [],
            firstByAlbum ?? [],
            addedTracks,
            addedAlbums,
            addedArtists,
            addedGenres,
            createdPlaylists,
            previous,
            older ?? []);

    private static YearRecapDto Build(YearRecapSource source) => YearRecapBuilder.Build(source, 2026, Start2026, End2026, true);

    private static YearRecapDto Snapshot(int year, IEnumerable<long> artistIds, IReadOnlyList<RecapMonthDto>? months = null, RecapTotalsDto? totals = null)
        => new()
        {
            Year = year,
            IsFinal = true,
            Totals = totals ?? new RecapTotalsDto(),
            Months = months ?? [],
            Artists = artistIds.Select(id => new RecapArtistDto { Id = id, Name = $"Artist {id}" }).ToList()
        };

    [Fact(DisplayName = "build_computes_exact_totals_and_excludes_skipped_listens")]
    public void Build_Totals_ExactAndExcludeSkipped()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(1, new DateTime(2026, 1, 5, 10, 0, 0), 1, 1, 1, duration: 120),
            Event(1, new DateTime(2026, 1, 5, 11, 0, 0), 1, 1, 1, duration: 120),
            Event(1, new DateTime(2026, 1, 6, 10, 0, 0), 1, 1, 1, duration: 120),
            Event(2, new DateTime(2026, 2, 1, 9, 0, 0), 2, 2, 2, duration: 60),
            Event(3, new DateTime(2026, 2, 1, 9, 30, 0), 1, 1, 1, duration: 180),
            Event(4, new DateTime(2026, 3, 1, 9, 0, 0), 3, 3, 3, duration: 500, skipped: true)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal(5, recap.Totals.Listens);
        Assert.Equal(10, recap.Totals.Minutes);
        Assert.Equal(3, recap.Totals.Tracks);
        Assert.Equal(2, recap.Totals.Artists);
        Assert.Equal(2, recap.Totals.Albums);
        Assert.Equal(2, recap.Totals.Genres);
        Assert.Equal(3, recap.Totals.ActiveDays);
    }

    [Fact(DisplayName = "build_ranks_tops_by_listens_then_minutes_with_ids_and_names")]
    public void Build_Tops_OrderedByListensThenMinutes()
    {
        // Arrange
        DateTime day = new(2026, 5, 1, 10, 0, 0);
        YearRecapSource source = Source(
        [
            Event(10, day.AddMinutes(1), duration: 100),
            Event(10, day.AddMinutes(2), duration: 100),
            Event(10, day.AddMinutes(3), duration: 100),
            Event(20, day.AddMinutes(4), duration: 600),
            Event(20, day.AddMinutes(5), duration: 600),
            Event(30, day.AddMinutes(6), duration: 60),
            Event(30, day.AddMinutes(7), duration: 60),
            Event(5, day.AddMinutes(8), duration: 60),
            Event(5, day.AddMinutes(9), duration: 60)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal([10L, 20L, 5L, 30L], recap.TopTracks.Select(t => t.Id));
        Assert.Equal("Track 10", recap.TopTracks[0].Name);
        Assert.Equal("Artist 1", recap.TopTracks[0].Subtitle);
        Assert.Equal(1, recap.TopTracks[0].AlbumId);
        Assert.Equal(3, recap.TopTracks[0].Listens);
    }

    [Fact(DisplayName = "build_ranks_genres_by_minutes_first")]
    public void Build_TopGenres_MinutesFirst()
    {
        // Arrange
        DateTime day = new(2026, 5, 1, 10, 0, 0);
        YearRecapSource source = Source(
        [
            Event(1, day, genreId: 1, duration: 60),
            Event(2, day.AddMinutes(1), genreId: 1, duration: 60),
            Event(3, day.AddMinutes(2), genreId: 1, duration: 60),
            Event(4, day.AddMinutes(3), genreId: 2, duration: 600)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal([2L, 1L], recap.TopGenres.Select(g => g.Id));
        Assert.Equal("Genre 2", recap.TopGenres[0].Name);
    }

    [Fact(DisplayName = "build_keeps_twelve_months_and_empty_month_has_no_top_artist")]
    public void Build_Months_AlwaysTwelveWithEmptyMonthNull()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(1, new DateTime(2026, 7, 10, 10, 0, 0), artistId: 1),
            Event(2, new DateTime(2026, 9, 10, 10, 0, 0), artistId: 2),
            Event(2, new DateTime(2026, 9, 11, 10, 0, 0), artistId: 2)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal(12, recap.Months.Count);
        Assert.Equal(Enumerable.Range(1, 12), recap.Months.Select(m => m.Month));
        Assert.Null(recap.Months[7].TopArtist);
        Assert.Equal(0, recap.Months[7].Listens);
        Assert.Equal(1, recap.Months[6].TopArtist!.Id);
        Assert.Equal(2, recap.Months[8].TopArtist!.Id);
    }

    [Fact(DisplayName = "build_artist_race_counts_the_listens_of_each_top_artist_in_each_month")]
    public void Build_ArtistRace_MonthlyListens()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(1, new DateTime(2026, 1, 10, 10, 0, 0), artistId: 1),
            Event(2, new DateTime(2026, 2, 10, 10, 0, 0), artistId: 2),
            Event(2, new DateTime(2026, 2, 11, 10, 0, 0), artistId: 2),
            Event(2, new DateTime(2026, 12, 31, 23, 0, 0), artistId: 2),
            Event(2, new DateTime(2026, 12, 30, 23, 0, 0), artistId: 2, skipped: true)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        RecapArtistRaceDto artist1 = recap.ArtistRace.Single(a => a.ArtistId == 1);
        RecapArtistRaceDto artist2 = recap.ArtistRace.Single(a => a.ArtistId == 2);
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], artist1.MonthlyListens);
        Assert.Equal([0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], artist2.MonthlyListens);
    }

    [Fact(DisplayName = "build_artist_race_months_add_up_to_the_listens_of_the_top_artists")]
    public void Build_ArtistRace_MonthsSumToTopArtistListens()
    {
        // Arrange
        List<RecapListeningEvent> events = [];
        for (int i = 0; i < 60; i++)
        {
            events.Add(Event(i, new DateTime(2026, 1 + i % 12, 1 + i % 28, 10, 0, 0), artistId: 1 + i % 7, skipped: i % 9 == 0));
        }

        // Act
        YearRecapDto recap = Build(Source(events));

        // Assert
        Assert.Equal(recap.TopArtists.Select(a => a.Id), recap.ArtistRace.Select(a => a.ArtistId));
        Assert.All(recap.ArtistRace, race => Assert.Equal(recap.TopArtists.Single(a => a.Id == race.ArtistId).Listens, race.MonthlyListens.Sum()));
    }

    [Fact(DisplayName = "build_classifies_a_late_utc_listen_on_the_next_local_day_in_paris")]
    public void Build_ParisZone_LateUtcListenFallsOnNextLocalDay()
    {
        // Arrange
        TimeZoneInfo paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        DateTime utc = new(2026, 12, 31, 23, 30, 0, DateTimeKind.Utc);
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, paris);
        YearRecapSource source = Source([Event(1, local)]);

        // Act
        YearRecapDto in2027 = YearRecapBuilder.Build(source, 2027, new DateTime(2027, 1, 1), new DateTime(2028, 1, 1), true);
        YearRecapDto in2026 = Build(source);

        // Assert
        Assert.Equal(new DateTime(2027, 1, 1, 0, 30, 0), local);
        Assert.Equal(1, in2027.Months[0].Listens);
        Assert.Equal(new DateOnly(2027, 1, 1), in2027.CalendarDays.Single().Date);
        Assert.Equal(0, in2026.Totals.Listens);
    }

    [Fact(DisplayName = "build_computes_peak_hour_peak_day_and_meteorological_seasons")]
    public void Build_Rhythms_PeakHourDayAndSeasons()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(1, new DateTime(2026, 1, 5, 22, 0, 0)),
            Event(2, new DateTime(2026, 12, 7, 22, 30, 0)),
            Event(3, new DateTime(2026, 2, 2, 9, 0, 0)),
            Event(4, new DateTime(2026, 5, 31, 13, 0, 0)),
            Event(5, new DateTime(2026, 6, 1, 14, 0, 0)),
            Event(6, new DateTime(2026, 11, 30, 15, 0, 0))
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal(22, recap.Rhythms.PeakHour);
        Assert.Equal(DayOfWeek.Monday, recap.Rhythms.PeakDayOfWeek);
        Assert.Equal(3, recap.Rhythms.Seasons.Single(s => s.Season == RecapSeason.Winter).Listens);
        Assert.Equal(1, recap.Rhythms.Seasons.Single(s => s.Season == RecapSeason.Spring).Listens);
        Assert.Equal(1, recap.Rhythms.Seasons.Single(s => s.Season == RecapSeason.Summer).Listens);
        Assert.Equal(1, recap.Rhythms.Seasons.Single(s => s.Season == RecapSeason.Autumn).Listens);
    }

    [Fact(DisplayName = "build_finds_longest_streak_and_record_day_with_tie_breaks")]
    public void Build_StreakAndRecordDay_WithTies()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(1, new DateTime(2026, 3, 1, 10, 0, 0), duration: 60),
            Event(1, new DateTime(2026, 3, 2, 10, 0, 0), duration: 60),
            Event(1, new DateTime(2026, 3, 3, 10, 0, 0), duration: 60),
            Event(1, new DateTime(2026, 3, 5, 10, 0, 0), duration: 600),
            Event(1, new DateTime(2026, 3, 7, 10, 0, 0), duration: 600),
            Event(1, new DateTime(2026, 3, 8, 10, 0, 0), duration: 60),
            Event(1, new DateTime(2026, 3, 5, 11, 0, 0), duration: 600),
            Event(1, new DateTime(2026, 3, 7, 11, 0, 0), duration: 600),
            Event(1, new DateTime(2026, 3, 8, 11, 0, 0), duration: 60),
            Event(1, new DateTime(2026, 3, 4, 10, 0, 0), duration: 60)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal(5, recap.Rhythms.LongestStreakDays);
        Assert.Equal(new DateOnly(2026, 3, 5), recap.Rhythms.RecordDay!.Date);
        Assert.Equal(2, recap.Rhythms.RecordDay.Listens);
    }

    [Fact(DisplayName = "build_returns_first_and_last_listen_by_local_time")]
    public void Build_FirstAndLastListen()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(2, new DateTime(2026, 8, 1, 10, 0, 0)),
            Event(1, new DateTime(2026, 1, 2, 10, 0, 0)),
            Event(3, new DateTime(2026, 11, 20, 10, 0, 0))
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal(1, recap.Rhythms.FirstListen!.TrackId);
        Assert.Equal("Track 1", recap.Rhythms.FirstListen.Title);
        Assert.Equal(3, recap.Rhythms.LastListen!.TrackId);
    }

    [Fact(DisplayName = "build_discoveries_with_previous_snapshot_exclude_artists_heard_before")]
    public void Build_Discoveries_WithPreviousSnapshot_ExcludesKnownArtists()
    {
        // Arrange
        YearRecapSource source = Source(
            [
                Event(1, new DateTime(2026, 4, 1, 10, 0, 0), artistId: 1, albumId: 1),
                Event(2, new DateTime(2026, 4, 2, 10, 0, 0), artistId: 2, albumId: 2)
            ],
            previous: Snapshot(2025, [1]),
            firstByArtist: new Dictionary<long, DateTime> { [1] = new DateTime(2025, 6, 1), [2] = new DateTime(2026, 4, 2, 10, 0, 0) },
            firstByAlbum: new Dictionary<long, DateTime> { [1] = new DateTime(2025, 6, 1), [2] = new DateTime(2026, 4, 2, 10, 0, 0) },
            addedTracks: 7,
            addedAlbums: 2,
            addedArtists: 4,
            addedGenres: 1,
            createdPlaylists: 3);

        // Act
        YearRecapDto recap = YearRecapBuilder.Build(source, 2026, Start2026, End2026, true);

        // Assert
        Assert.Equal([2L], recap.Discoveries.NewArtists!.Select(a => a.Id));
        Assert.Equal([2L], recap.Discoveries.NewAlbums!.Select(a => a.Id));
        Assert.Equal(1, recap.Discoveries.NewArtistCount);
        Assert.Equal(7, recap.Discoveries.AddedTracks);
        Assert.Equal(2, recap.Discoveries.AddedAlbums);
        Assert.Equal(4, recap.Discoveries.AddedArtists);
        Assert.Equal(1, recap.Discoveries.AddedGenres);
        Assert.Equal(3, recap.Discoveries.CreatedPlaylists);
    }

    [Fact(DisplayName = "build_discoveries_without_previous_snapshot_keep_only_library_additions")]
    public void Build_Discoveries_WithoutPreviousSnapshot_OnlyAdditions()
    {
        // Arrange
        YearRecapSource source = Source(
            [Event(1, new DateTime(2026, 4, 1, 10, 0, 0))],
            firstByArtist: new Dictionary<long, DateTime> { [1] = new DateTime(2026, 4, 1, 10, 0, 0) },
            addedTracks: 12,
            addedAlbums: 3,
            addedArtists: 5,
            addedGenres: 2,
            createdPlaylists: 1);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Null(recap.Discoveries.NewArtists);
        Assert.Null(recap.Discoveries.NewAlbums);
        Assert.Equal(12, recap.Discoveries.AddedTracks);
        Assert.Equal(3, recap.Discoveries.AddedAlbums);
        Assert.Equal(5, recap.Discoveries.AddedArtists);
        Assert.Equal(2, recap.Discoveries.AddedGenres);
        Assert.Equal(1, recap.Discoveries.CreatedPlaylists);
    }

    [Fact(DisplayName = "build_discoveries_without_previous_snapshot_use_the_listening_history_before_the_year")]
    public void Build_Discoveries_WithoutPreviousSnapshot_UsesEarlierHistory()
    {
        // Arrange
        YearRecapSource source = Source(
            [
                Event(1, new DateTime(2026, 4, 1, 10, 0, 0), artistId: 1, albumId: 1),
                Event(2, new DateTime(2026, 4, 2, 10, 0, 0), artistId: 2, albumId: 2)
            ],
            firstByArtist: new Dictionary<long, DateTime> { [1] = new DateTime(2019, 6, 1), [2] = new DateTime(2026, 4, 2, 10, 0, 0) },
            firstByAlbum: new Dictionary<long, DateTime> { [1] = new DateTime(2019, 6, 1), [2] = new DateTime(2026, 4, 2, 10, 0, 0) });

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal([2L], recap.Discoveries.NewArtists!.Select(a => a.Id));
        Assert.Equal([2L], recap.Discoveries.NewAlbums!.Select(a => a.Id));
        Assert.Equal(1, recap.Discoveries.NewAlbumCount);
        Assert.Null(recap.Loyalty);
    }

    [Fact(DisplayName = "build_loyalty_lists_faithful_and_returning_artists_from_snapshots")]
    public void Build_Loyalty_FaithfulAndReturning()
    {
        // Arrange
        YearRecapDto previous = Snapshot(2026, [1, 2]);
        YearRecapDto older = Snapshot(2025, [1, 3]);
        YearRecapSource source = Source(
            [
                Event(1, new DateTime(2027, 2, 1, 10, 0, 0), artistId: 1),
                Event(2, new DateTime(2027, 2, 2, 10, 0, 0), artistId: 3),
                Event(3, new DateTime(2027, 2, 3, 10, 0, 0), artistId: 4)
            ],
            previous: previous,
            older: [older]);

        // Act
        YearRecapDto recap = YearRecapBuilder.Build(source, 2027, new DateTime(2027, 1, 1), new DateTime(2028, 1, 1), true);

        // Assert
        RecapLoyalArtistDto faithful = Assert.Single(recap.Loyalty!.Faithful);
        Assert.Equal(1, faithful.ArtistId);
        Assert.Equal(3, faithful.ConsecutiveYears);
        RecapLoyalArtistDto returning = Assert.Single(recap.Loyalty.Returning);
        Assert.Equal(3, returning.ArtistId);
        Assert.Equal(2025, returning.LastSeenYear);
    }

    [Fact(DisplayName = "build_hides_comparative_sections_without_previous_snapshot")]
    public void Build_WithoutPreviousSnapshot_ComparativeSectionsNull()
    {
        // Arrange
        YearRecapSource source = Source([Event(1, new DateTime(2026, 2, 1, 10, 0, 0))]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Null(recap.PreviousTotals);
        Assert.Null(recap.Loyalty);
    }

    [Fact(DisplayName = "build_final_year_compares_with_the_whole_previous_year")]
    public void Build_Final_PreviousTotalsAreTheSnapshotTotals()
    {
        // Arrange
        RecapTotalsDto previousTotals = new() { Listens = 900, Minutes = 4000, Tracks = 300 };
        YearRecapSource source = Source(
            [Event(1, new DateTime(2027, 2, 1, 10, 0, 0))],
            previous: Snapshot(2026, [1], totals: previousTotals));

        // Act
        YearRecapDto recap = YearRecapBuilder.Build(source, 2027, new DateTime(2027, 1, 1), new DateTime(2028, 1, 1), true);

        // Assert
        Assert.Same(previousTotals, recap.PreviousTotals);
        Assert.False(recap.PreviousTotalsIsPartial);
    }

    [Fact(DisplayName = "build_december_preview_compares_with_the_same_months_of_the_previous_year")]
    public void Build_Preview_PreviousTotalsSumTheSameMonths()
    {
        // Arrange
        List<RecapMonthDto> months = Enumerable.Range(1, 12)
            .Select(m => new RecapMonthDto { Month = m, Listens = 10, Minutes = 100 })
            .ToList();
        YearRecapSource source = Source(
            [Event(1, new DateTime(2027, 2, 1, 10, 0, 0))],
            previous: Snapshot(2026, [1], months, new RecapTotalsDto { Listens = 120, Minutes = 1200 }));

        // Act
        YearRecapDto recap = YearRecapBuilder.Build(source, 2027, new DateTime(2027, 1, 1), new DateTime(2027, 12, 1), false);

        // Assert
        Assert.Equal(110, recap.PreviousTotals!.Listens);
        Assert.Equal(1100, recap.PreviousTotals.Minutes);
        Assert.True(recap.PreviousTotalsIsPartial);
        Assert.False(recap.IsFinal);
        Assert.Equal(new DateTime(2027, 12, 1), recap.PeriodEndLocal);
    }

    [Fact(DisplayName = "build_decades_put_missing_or_zero_album_years_in_an_unknown_bucket")]
    public void Build_Decades_UnknownBucketAndPercentagesSumToHundred()
    {
        // Arrange
        DateTime day = new(2026, 5, 1, 10, 0, 0);
        YearRecapSource source = Source(
        [
            Event(1, day, albumYear: 1994),
            Event(2, day.AddMinutes(1), albumYear: 1999),
            Event(3, day.AddMinutes(2), albumYear: 2003),
            Event(4, day.AddMinutes(3), albumYear: null),
            Event(5, day.AddMinutes(4), albumYear: 0),
            Event(6, day.AddMinutes(5), albumId: null, albumYear: null)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal(new int?[] { 1990, 2000, null }, recap.Decades.Select(d => d.Decade));
        Assert.Equal(2, recap.Decades[0].Listens);
        Assert.Equal(3, recap.Decades[2].Listens);
        Assert.Equal(100, recap.Decades.Sum(d => d.Percent), 6);
    }

    [Fact(DisplayName = "build_caps_top_track_ids_at_one_hundred_in_rank_order")]
    public void Build_TopTrackIds_CappedAtHundred()
    {
        // Arrange
        DateTime day = new(2026, 5, 1, 10, 0, 0);
        List<RecapListeningEvent> events = Enumerable.Range(1, 120)
            .Select(id => Event(id, day.AddMinutes(id), duration: 100))
            .ToList();
        events.Add(Event(120, day.AddMinutes(500), duration: 100));

        // Act
        YearRecapDto recap = Build(Source(events));

        // Assert
        Assert.Equal(100, recap.TopTrackIds.Count);
        Assert.Equal(120, recap.TopTrackIds[0]);
        Assert.Equal(1, recap.TopTrackIds[1]);
        Assert.Equal(5, recap.TopTracks.Count);
    }

    [Fact(DisplayName = "build_lists_distinct_artists_with_their_names")]
    public void Build_Artists_DistinctWithNames()
    {
        // Arrange
        DateTime day = new(2026, 5, 1, 10, 0, 0);
        YearRecapSource source = Source(
        [
            Event(1, day, artistId: 2),
            Event(2, day.AddMinutes(1), artistId: 2),
            Event(3, day.AddMinutes(2), artistId: 1),
            Event(4, day.AddMinutes(3), artistId: null)
        ]);

        // Act
        YearRecapDto recap = Build(source);

        // Assert
        Assert.Equal([1L, 2L], recap.Artists.Select(a => a.Id));
        Assert.Equal("Artist 2", recap.Artists[1].Name);
    }

    [Fact(DisplayName = "build_ignores_events_outside_the_period")]
    public void Build_EventsOutsidePeriod_Ignored()
    {
        // Arrange
        YearRecapSource source = Source(
        [
            Event(1, new DateTime(2026, 11, 30, 23, 59, 0)),
            Event(2, new DateTime(2026, 12, 1, 0, 0, 0))
        ]);

        // Act
        YearRecapDto recap = YearRecapBuilder.Build(source, 2026, Start2026, new DateTime(2026, 12, 1), false);

        // Assert
        Assert.Equal(1, recap.Totals.Listens);
    }
}