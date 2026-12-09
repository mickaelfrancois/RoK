using CommunityToolkit.Mvvm.Input;

namespace Rok.ViewModels.Recap;

/// <summary>A total of the recap. <see cref="Diff"/> is empty when no comparison applies. <see cref="Glyph"/> is a Segoe Fluent Icons character.</summary>
public record RecapStatViewModel(string Label, string Value, string Diff, string Glyph);

/// <summary>A ranked track, artist or album. <see cref="CoverPath"/> is null when the cover is unknown or missing.</summary>
public record RecapRankItemViewModel(int Rank, string Name, string Subtitle, string ListensText, string? CoverPath)
{
    /// <summary>The rank followed by the name, for a tile that has no room for a separate rank badge.</summary>
    public string RankedName => $"{Rank}. {Name}";

    /// <summary>The rank with a leading number sign.</summary>
    public string RankText => $"#{Rank}";

    /// <summary>The text a screen reader announces for the tile: the name, the subtitle when there is one, and the listens.</summary>
    public string AccessibleName => string.IsNullOrEmpty(Subtitle) ? $"{Name}, {ListensText}" : $"{Name}, {Subtitle}, {ListensText}";

    /// <summary>Opens the page of the album or the artist. Null when the item has no page to open.</summary>
    public IRelayCommand? OpenCommand { get; init; }
}

/// <summary>A ranked genre. <see cref="Percent"/> (0 to 100) is its share of the listening time of the year and fills the bar.</summary>
public record RecapGenreViewModel(int Rank, string Name, string PercentText, double Percent);

/// <summary>A cover of the recap panel. <see cref="CoverPath"/> is null when the cover is unknown or missing.</summary>
public record RecapCoverViewModel(string? CoverPath);

/// <summary>A label with a value, used by the rhythms, the discoveries, the loyalty and the seasons.</summary>
public record RecapFactViewModel(string Label, string Value)
{
    /// <summary>Opens the page of the artist or the album named by <see cref="Label"/>. Null for a plain fact.</summary>
    public IRelayCommand? OpenCommand { get; init; }
}

/// <summary>A month of the year. A month without listens is quiet and has no top artist.</summary>
public record RecapMonthViewModel(string Name, string ListensText, string TopArtist, double Intensity, bool IsQuiet)
{
    /// <summary>Opens the page of the top artist of the month. Null for a quiet month.</summary>
    public IRelayCommand? OpenTopArtistCommand { get; init; }
}

/// <summary>The listens of a top artist in one month. <see cref="Intensity"/> is relative to the busiest month of the five artists.</summary>
public record RecapRaceCellViewModel(string Text, double Intensity, string Tooltip);

/// <summary>One of the five top artists of the year: its listens in each of the twelve months and over the year.</summary>
public record RecapRaceRowViewModel(string Name, string TotalText, IReadOnlyList<RecapRaceCellViewModel> Cells)
{
    /// <summary>Opens the page of the artist.</summary>
    public IRelayCommand? OpenCommand { get; init; }
}

/// <summary>A day of the calendar. A cell outside the year is transparent but keeps its place, so the weekday rows stay aligned.</summary>
public record RecapCalendarCellViewModel(bool IsInYear, double Intensity, string? Tooltip)
{
    public double CellOpacity => IsInYear ? 1 : 0;
}

/// <summary>A month name above the calendar, as wide as the weeks the month starts in.</summary>
public record RecapCalendarMonthLabelViewModel(string Label, double Width);

/// <summary>A weekday row of the calendar: 53 weeks of cells.</summary>
public record RecapCalendarRowViewModel(string DayLabel, IReadOnlyList<RecapCalendarCellViewModel> Cells);

/// <summary>A decade of album release and its share of the listens.</summary>
public record RecapDecadeViewModel(string Label, string PercentText, double Percent);

/// <summary>The arguments of the navigation to the recap page.</summary>
public sealed record YearRecapOpenArgs(int Year);