using Rok.Application.Features.Insights;

namespace Rok.Application.Features.Recap;

/// <summary>
/// The yearly listening recap. It is persisted as JSON, so every member has a default: a missing field reads back as its default value.
/// </summary>
public sealed record YearRecapDto
{
    /// <summary>The current version of the persisted layout.</summary>
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public int Year { get; init; }

    /// <summary>True when the recap covers the whole year, false for a December preview.</summary>
    public bool IsFinal { get; init; }

    /// <summary>The exclusive end of the covered period, in local time.</summary>
    public DateTime PeriodEndLocal { get; init; }

    public RecapTotalsDto Totals { get; init; } = new();

    /// <summary>The previous year over the same months, or null when no snapshot of the previous year exists.</summary>
    public RecapTotalsDto? PreviousTotals { get; init; }

    /// <summary>True when <see cref="PreviousTotals"/> only holds listens and minutes (preview compared on the same months).</summary>
    public bool PreviousTotalsIsPartial { get; init; }

    public IReadOnlyList<RecapRankedItemDto> TopTracks { get; init; } = [];
    public IReadOnlyList<RecapRankedItemDto> TopArtists { get; init; } = [];
    public IReadOnlyList<RecapRankedItemDto> TopAlbums { get; init; } = [];
    public IReadOnlyList<RecapRankedItemDto> TopGenres { get; init; } = [];
    public IReadOnlyList<RecapMonthDto> Months { get; init; } = [];
    public IReadOnlyList<RecapArtistRaceDto> ArtistRace { get; init; } = [];
    public IReadOnlyList<RecapCalendarDayDto> CalendarDays { get; init; } = [];
    public RecapRhythmsDto Rhythms { get; init; } = new();
    public RecapDiscoveriesDto Discoveries { get; init; } = new();

    /// <summary>Faithful and returning artists, or null when no snapshot of the previous year exists.</summary>
    public RecapLoyaltyDto? Loyalty { get; init; }

    public IReadOnlyList<RecapDecadeDto> Decades { get; init; } = [];
    public RecapProfileDto Profile { get; init; } = new();

    /// <summary>Every distinct artist listened to during the period, with the name as text.</summary>
    public IReadOnlyList<RecapArtistDto> Artists { get; init; } = [];

    /// <summary>The ids of the 100 most listened tracks, in rank order.</summary>
    public IReadOnlyList<long> TopTrackIds { get; init; } = [];
}

/// <summary>Whole-period figures. Minutes are the played duration of the counted listens.</summary>
public sealed record RecapTotalsDto
{
    public int Listens { get; init; }
    public long Minutes { get; init; }
    public int Tracks { get; init; }
    public int Artists { get; init; }
    public int Albums { get; init; }
    public int Genres { get; init; }
    public int ActiveDays { get; init; }
}

/// <summary>A ranked track, artist, album or genre. The name is kept as text because the row may be deleted later.</summary>
public sealed record RecapRankedItemDto
{
    public long Id { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>The artist name for a track or an album, empty otherwise.</summary>
    public string Subtitle { get; init; } = string.Empty;

    /// <summary>The album used for the cover, when known.</summary>
    public long? AlbumId { get; init; }

    public int Listens { get; init; }
    public long Minutes { get; init; }
}

/// <summary>One month of the year, always present even when empty.</summary>
public sealed record RecapMonthDto
{
    public int Month { get; init; }
    public int Listens { get; init; }
    public long Minutes { get; init; }
    public RecapRankedItemDto? TopArtist { get; init; }
}

/// <summary>The listens of one of the top artists of the year in each month (index 0 = January).</summary>
public sealed record RecapArtistRaceDto
{
    public long ArtistId { get; init; }
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<int> MonthlyListens { get; init; } = [];
}

/// <summary>A day with at least one counted listen.</summary>
public sealed record RecapCalendarDayDto
{
    public DateOnly Date { get; init; }
    public int Listens { get; init; }
    public long Minutes { get; init; }
}

/// <summary>The seasons, meteorological and inside the calendar year.</summary>
public enum RecapSeason
{
    Winter,
    Spring,
    Summer,
    Autumn
}

/// <summary>Listens and minutes of one season.</summary>
public sealed record RecapSeasonDto
{
    public RecapSeason Season { get; init; }
    public int Listens { get; init; }
    public long Minutes { get; init; }
}

/// <summary>A single listen, used for the first and the last track of the period.</summary>
public sealed record RecapMomentDto
{
    public long TrackId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ArtistName { get; init; } = string.Empty;
    public long? AlbumId { get; init; }
    public DateTime PlayedAtLocal { get; init; }
}

public sealed record RecapRhythmsDto
{
    /// <summary>The hour (0-23) with the most listens, -1 when there is none.</summary>
    public int PeakHour { get; init; } = -1;

    public DayOfWeek? PeakDayOfWeek { get; init; }
    public IReadOnlyList<RecapSeasonDto> Seasons { get; init; } = [];

    /// <summary>The longest run of consecutive local days with at least one counted listen.</summary>
    public int LongestStreakDays { get; init; }

    public RecapCalendarDayDto? RecordDay { get; init; }
    public RecapMomentDto? FirstListen { get; init; }
    public RecapMomentDto? LastListen { get; init; }
}

public sealed record RecapDiscoveriesDto
{
    public int AddedTracks { get; init; }
    public int AddedAlbums { get; init; }

    /// <summary>Artists added to the library during the year. Null in a recap frozen before this count existed.</summary>
    public int? AddedArtists { get; init; }

    /// <summary>Genres added to the library during the year. Null in a recap frozen before this count existed.</summary>
    public int? AddedGenres { get; init; }

    /// <summary>Playlists created during the year. Null in a recap frozen before this count existed.</summary>
    public int? CreatedPlaylists { get; init; }

    /// <summary>Artists first listened to during the year. Null when the previous year has no snapshot.</summary>
    public IReadOnlyList<RecapRankedItemDto>? NewArtists { get; init; }

    public int NewArtistCount { get; init; }

    /// <summary>Albums first listened to during the year. Null when the previous year has no snapshot.</summary>
    public IReadOnlyList<RecapRankedItemDto>? NewAlbums { get; init; }

    public int NewAlbumCount { get; init; }
}

/// <summary>An artist kept across years. <see cref="ConsecutiveYears"/> counts the current year.</summary>
public sealed record RecapLoyalArtistDto
{
    public long ArtistId { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Listens { get; init; }
    public int ConsecutiveYears { get; init; }
    public int LastSeenYear { get; init; }
}

public sealed record RecapLoyaltyDto
{
    public IReadOnlyList<RecapLoyalArtistDto> Faithful { get; init; } = [];
    public IReadOnlyList<RecapLoyalArtistDto> Returning { get; init; } = [];
}

/// <summary>The share of listens of a decade of album release. A null decade is the albums without a known year.</summary>
public sealed record RecapDecadeDto
{
    public int? Decade { get; init; }
    public int Listens { get; init; }
    public double Percent { get; init; }
}

public sealed record RecapProfileDto
{
    public ListeningProfile Profile { get; init; }
    public IReadOnlyList<BadgeDto> Badges { get; init; } = [];
    public double SkipRate { get; init; }
    public double ReplayRate { get; init; }
    public int LongSessionCount { get; init; }
}

public sealed record RecapArtistDto
{
    public long Id { get; init; }
    public string Name { get; init; } = string.Empty;
}