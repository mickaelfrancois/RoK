namespace Rok.ViewModels.Recap;

/// <summary>A total of the recap. <see cref="Diff"/> is empty when no comparison applies.</summary>
public record RecapStatViewModel(string Label, string Value, string Diff);

/// <summary>A ranked track, artist or album. <see cref="CoverPath"/> is null when the cover is unknown or missing.</summary>
public record RecapRankItemViewModel(int Rank, string Name, string Subtitle, string ListensText, string? CoverPath)
{
    /// <summary>The rank followed by the name, for a tile that has no room for a separate rank badge.</summary>
    public string RankedName => $"{Rank}. {Name}";

    /// <summary>The rank with a leading number sign.</summary>
    public string RankText => $"#{Rank}";
}

/// <summary>A ranked genre. <see cref="Percent"/> (0 to 100) is its share of the listening time of the year and fills the bar.</summary>
public record RecapGenreViewModel(int Rank, string Name, string PercentText, double Percent);

/// <summary>A cover of the recap panel. <see cref="CoverPath"/> is null when the cover is unknown or missing.</summary>
public record RecapCoverViewModel(string? CoverPath);

/// <summary>A label with a value, used by the rhythms, the discoveries, the loyalty and the seasons.</summary>
public record RecapFactViewModel(string Label, string Value);

/// <summary>A month of the year. A month without listens is quiet and has no top artist.</summary>
public record RecapMonthViewModel(string Name, string ListensText, string TopArtist, double Intensity, bool IsQuiet);

/// <summary>The cumulative rank of an artist at the end of a month.</summary>
public record RecapRaceCellViewModel(string RankText, bool IsLeader);

/// <summary>An artist of the race: five of them, twelve months each.</summary>
public record RecapRaceRowViewModel(string Name, IReadOnlyList<RecapRaceCellViewModel> Cells);

/// <summary>A day of the calendar. A cell outside the year is invisible.</summary>
public record RecapCalendarCellViewModel(bool IsInYear, double Intensity, string Tooltip);

/// <summary>A weekday row of the calendar: 53 weeks of cells.</summary>
public record RecapCalendarRowViewModel(string DayLabel, IReadOnlyList<RecapCalendarCellViewModel> Cells);

/// <summary>A decade of album release and its share of the listens.</summary>
public record RecapDecadeViewModel(string Label, string PercentText, double Percent);

/// <summary>The arguments of the navigation to the recap page.</summary>
public sealed record YearRecapOpenArgs(int Year);