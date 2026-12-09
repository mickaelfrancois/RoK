using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Rok.Application.Features.Insights;
using Rok.Application.Features.Recap;
using Rok.Infrastructure.Repositories;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class YearRecapRepositoryTests
{
    private static readonly DateTimeOffset FrozenMoment = new(2027, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static readonly JsonSerializerOptions ComparisonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    private static YearRecapRepository CreateRepository(SqliteDatabaseFixture fixture)
        => new(fixture.Connection, NullLogger<YearRecapRepository>.Instance, new FakeTimeProvider(FrozenMoment));

    private static RecapRankedItemDto Item(long id, string name) => new() { Id = id, Name = name, Subtitle = "sub", AlbumId = id + 100, Listens = 7, Minutes = 21 };

    private static YearRecapDto CreateFullRecap(int year = 2026) => new()
    {
        Year = year,
        IsFinal = true,
        PeriodEndLocal = new DateTime(year + 1, 1, 1),
        Totals = new RecapTotalsDto { Listens = 10, Minutes = 30, Tracks = 4, Artists = 3, Albums = 2, Genres = 1, ActiveDays = 5 },
        PreviousTotals = new RecapTotalsDto { Listens = 8, Minutes = 24 },
        PreviousTotalsIsPartial = true,
        TopTracks = [Item(1, "t1"), Item(2, "t2")],
        TopArtists = [Item(3, "a1")],
        TopAlbums = [Item(4, "al1")],
        TopGenres = [Item(5, "g1")],
        Months = [new RecapMonthDto { Month = 1, Listens = 2, Minutes = 6, TopArtist = Item(3, "a1") }],
        ArtistRace = [new RecapArtistRaceDto { ArtistId = 3, Name = "a1", MonthlyListens = [1, 2, 0] }],
        CalendarDays = [new RecapCalendarDayDto { Date = new DateOnly(year, 3, 4), Listens = 2, Minutes = 6 }],
        Rhythms = new RecapRhythmsDto
        {
            PeakHour = 21,
            PeakDayOfWeek = DayOfWeek.Friday,
            Seasons = [new RecapSeasonDto { Season = RecapSeason.Summer, Listens = 3, Minutes = 9 }],
            LongestStreakDays = 4,
            RecordDay = new RecapCalendarDayDto { Date = new DateOnly(year, 3, 4), Listens = 2, Minutes = 6 },
            FirstListen = new RecapMomentDto { TrackId = 1, Title = "t1", ArtistName = "a1", AlbumId = 104, PlayedAtLocal = new DateTime(year, 1, 1, 8, 0, 0) },
            LastListen = new RecapMomentDto { TrackId = 2, Title = "t2", ArtistName = "a1", PlayedAtLocal = new DateTime(year, 12, 31, 23, 0, 0) },
        },
        Discoveries = new RecapDiscoveriesDto { AddedTracks = 9, AddedAlbums = 2, AddedArtists = 3, AddedGenres = 1, CreatedPlaylists = 2, NewArtists = [Item(3, "a1")], NewArtistCount = 1, NewAlbums = null, NewAlbumCount = 0 },
        Loyalty = new RecapLoyaltyDto
        {
            Faithful = [new RecapLoyalArtistDto { ArtistId = 3, Name = "a1", Listens = 5, ConsecutiveYears = 2, LastSeenYear = year }],
            Returning = [],
        },
        Decades = [new RecapDecadeDto { Decade = 1990, Listens = 6, Percent = 60.5 }, new RecapDecadeDto { Decade = null, Listens = 4, Percent = 39.5 }],
        Profile = new RecapProfileDto { Profile = ListeningProfile.CuriousExplorer, Badges = [], SkipRate = 0.25, ReplayRate = 0.5, LongSessionCount = 1 },
        Artists = [new RecapArtistDto { Id = 3, Name = "a1" }],
        TopTrackIds = [1, 2],
    };

    private static string Json(YearRecapDto recap) => JsonSerializer.Serialize(recap, ComparisonOptions);

    [Fact(DisplayName = "when_a_full_recap_is_inserted_it_reads_back_identical")]
    public async Task TryInsertAsync_FullRecap_RoundTripsJson()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        YearRecapDto recap = CreateFullRecap();

        // Act
        bool inserted = await repository.TryInsertAsync(recap);
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.True(inserted);
        Assert.NotNull(read);
        Assert.Equal(Json(recap), Json(read));
        Assert.Equal(new DateOnly(2026, 3, 4), read.CalendarDays[0].Date);
        Assert.Equal(DayOfWeek.Friday, read.Rhythms.PeakDayOfWeek);
        Assert.Equal(RecapSeason.Summer, read.Rhythms.Seasons[0].Season);
        Assert.Null(read.Discoveries.NewAlbums);
        Assert.Null(read.Decades[1].Decade);
    }

    [Fact(DisplayName = "when_a_recap_is_inserted_the_row_holds_version_and_utc_freeze_date")]
    public async Task TryInsertAsync_Recap_StoresSchemaVersionAndFrozenAt()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);

        // Act
        await repository.TryInsertAsync(CreateFullRecap());
        DateTime frozenAt = DateTime.SpecifyKind(fixture.Connection.ExecuteScalar<DateTime>("SELECT frozenAt FROM yearRecaps WHERE year = 2026"), DateTimeKind.Utc);
        int version = fixture.Connection.ExecuteScalar<int>("SELECT schemaVersion FROM yearRecaps WHERE year = 2026");

        // Assert
        Assert.Equal(YearRecapDto.CurrentSchemaVersion, version);
        Assert.Equal(FrozenMoment.UtcDateTime, frozenAt);
    }

    [Fact(DisplayName = "when_the_same_year_is_inserted_twice_the_second_call_returns_false_and_keeps_the_payload")]
    public async Task TryInsertAsync_SameYearTwice_KeepsInitialPayload()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        YearRecapDto first = CreateFullRecap();
        YearRecapDto second = first with { Totals = new RecapTotalsDto { Listens = 999 } };
        await repository.TryInsertAsync(first);

        // Act
        bool inserted = await repository.TryInsertAsync(second);
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.False(inserted);
        Assert.NotNull(read);
        Assert.Equal(10, read.Totals.Listens);
    }

    [Fact(DisplayName = "when_json_has_an_unknown_field_it_is_ignored")]
    public async Task GetAsync_UnknownField_IsIgnored()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        await InsertRawAsync(fixture, 2026, 1, """{"schemaVersion":1,"year":2026,"futureField":{"a":1},"totals":{"listens":12,"unknown":true}}""");

        // Act
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.NotNull(read);
        Assert.Equal(2026, read.Year);
        Assert.Equal(12, read.Totals.Listens);
    }

    [Fact(DisplayName = "when_json_misses_fields_they_take_their_default")]
    public async Task GetAsync_MissingFields_TakeDefaults()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        await InsertRawAsync(fixture, 2026, 1, """{"year":2026}""");

        // Act
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.NotNull(read);
        Assert.Empty(read.TopTracks);
        Assert.Equal(-1, read.Rhythms.PeakHour);
        Assert.Null(read.PreviousTotals);
        Assert.Null(read.Loyalty);
        Assert.Equal(0, read.Totals.Listens);
    }

    [Fact(DisplayName = "when_a_recap_was_frozen_before_the_artist_genre_and_playlist_counts_they_read_back_null")]
    public async Task GetAsync_DiscoveriesWithoutNewCounts_ReadNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        await InsertRawAsync(fixture, 2026, 1, """{"year":2026,"discoveries":{"addedTracks":9,"addedAlbums":2}}""");

        // Act
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.NotNull(read);
        Assert.Equal(9, read.Discoveries.AddedTracks);
        Assert.Null(read.Discoveries.AddedArtists);
        Assert.Null(read.Discoveries.AddedGenres);
        Assert.Null(read.Discoveries.CreatedPlaylists);
    }

    [Fact(DisplayName = "when_the_payload_is_not_valid_json_the_recap_is_unavailable")]
    public async Task GetAsync_InvalidJson_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        await InsertRawAsync(fixture, 2026, 1, "{ not json");

        // Act
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.Null(read);
    }

    [Fact(DisplayName = "when_the_schema_version_is_newer_the_recap_is_unavailable")]
    public async Task GetAsync_NewerSchemaVersion_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        await InsertRawAsync(fixture, 2026, YearRecapDto.CurrentSchemaVersion + 1, """{"year":2026}""");

        // Act
        YearRecapDto? read = await repository.GetAsync(2026);

        // Assert
        Assert.Null(read);
    }

    [Fact(DisplayName = "when_the_year_has_no_row_get_returns_null")]
    public async Task GetAsync_UnknownYear_ReturnsNull()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);

        // Act
        YearRecapDto? read = await repository.GetAsync(2030);

        // Assert
        Assert.Null(read);
    }

    [Fact(DisplayName = "when_several_years_are_frozen_they_are_listed_in_ascending_order")]
    public async Task GetFrozenYearsAsync_SeveralYears_ReturnsAscending()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        YearRecapRepository repository = CreateRepository(fixture);
        await repository.TryInsertAsync(CreateFullRecap(2027));
        await repository.TryInsertAsync(CreateFullRecap(2026));

        // Act
        IReadOnlyList<int> years = await repository.GetFrozenYearsAsync();

        // Assert
        Assert.Equal([2026, 2027], years);
    }

    private static Task InsertRawAsync(SqliteDatabaseFixture fixture, int year, int schemaVersion, string payload)
        => fixture.Connection.ExecuteAsync(
            "INSERT INTO yearRecaps(year, schemaVersion, payload, frozenAt) VALUES (@year, @schemaVersion, @payload, @frozenAt)",
            new { year, schemaVersion, payload, frozenAt = FrozenMoment.UtcDateTime });
}