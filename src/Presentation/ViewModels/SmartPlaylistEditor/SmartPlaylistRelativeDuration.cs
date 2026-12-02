using System.Globalization;

namespace Rok.ViewModels.SmartPlaylistEditor;

public enum SmartPlaylistDurationUnit
{
    Days,
    Weeks,
    Months,
    Years
}

/// <summary>A number of days shown as an amount and a unit. Storage stays in days.</summary>
public readonly record struct SmartPlaylistRelativeDuration(int Amount, SmartPlaylistDurationUnit Unit)
{
    private const int DaysPerWeek = 7;
    private const int DaysPerMonth = 30;
    private const int DaysPerYear = 365;

    /// <summary>Longest duration kept, in days (100 years). Longer ones are saturated so that no date computed from them overflows.</summary>
    public const int MaxDays = 36500;

    /// <summary>Largest amount accepted, whatever the unit.</summary>
    public const int MaxAmount = MaxDays;

    /// <summary>Converts the duration back to stored days.</summary>
    /// <returns>Number of days, saturated to <see cref="MaxDays"/>.</returns>
    public int ToDays() => (int)Math.Min((long)Amount * DaysPerUnit(Unit), MaxDays);

    /// <summary>Stored form of the duration, in days.</summary>
    /// <returns>Invariant text of the number of days.</returns>
    public string ToStoredValue() => ToDays().ToString(CultureInfo.InvariantCulture);

    /// <summary>Picks the largest unit that divides the days exactly, else days.</summary>
    /// <param name="days">Stored number of days.</param>
    /// <returns>The amount and unit to display.</returns>
    public static SmartPlaylistRelativeDuration FromDays(int days)
    {
        if (days <= 0)
            return new SmartPlaylistRelativeDuration(days, SmartPlaylistDurationUnit.Days);

        SmartPlaylistDurationUnit[] largestFirst =
        [
            SmartPlaylistDurationUnit.Years,
            SmartPlaylistDurationUnit.Months,
            SmartPlaylistDurationUnit.Weeks
        ];

        foreach (SmartPlaylistDurationUnit unit in largestFirst)
        {
            int size = DaysPerUnit(unit);

            if (days % size == 0)
                return new SmartPlaylistRelativeDuration(days / size, unit);
        }

        return new SmartPlaylistRelativeDuration(days, SmartPlaylistDurationUnit.Days);
    }

    /// <summary>
    /// Unit shared by the bounds of a rule: the chosen unit when it divides every bound, else the largest unit that does, else days.
    /// Days are used as soon as a bound is negative or every bound is zero.
    /// </summary>
    /// <param name="days">Stored bounds that could be read, in days.</param>
    /// <param name="chosen">Unit picked by the user, if any.</param>
    /// <returns>The unit to display.</returns>
    public static SmartPlaylistDurationUnit CommonUnit(IReadOnlyCollection<int> days, SmartPlaylistDurationUnit? chosen)
    {
        if (days.Count == 0)
            return chosen ?? SmartPlaylistDurationUnit.Days;

        if (days.Any(day => day < 0) || days.All(day => day == 0))
            return SmartPlaylistDurationUnit.Days;

        if (chosen is SmartPlaylistDurationUnit picked && Divides(days, picked))
            return picked;

        SmartPlaylistDurationUnit[] largestFirst =
        [
            SmartPlaylistDurationUnit.Years,
            SmartPlaylistDurationUnit.Months,
            SmartPlaylistDurationUnit.Weeks
        ];

        return largestFirst.FirstOrDefault(unit => Divides(days, unit), SmartPlaylistDurationUnit.Days);
    }

    /// <summary>Amount of a number of days in a unit. The unit is expected to divide the days.</summary>
    /// <param name="days">Number of days.</param>
    /// <param name="unit">Unit.</param>
    /// <returns>The amount.</returns>
    public static int AmountIn(int days, SmartPlaylistDurationUnit unit) => days / DaysPerUnit(unit);

    /// <summary>Reads a stored value in days.</summary>
    /// <param name="stored">Stored text.</param>
    /// <param name="duration">Parsed duration when the text is a whole number of days.</param>
    /// <returns>True when the text could be read.</returns>
    public static bool TryFromStoredValue(string? stored, out SmartPlaylistRelativeDuration duration)
    {
        if (int.TryParse(stored, NumberStyles.Integer, CultureInfo.InvariantCulture, out int days))
        {
            duration = FromDays(days);
            return true;
        }

        duration = default;
        return false;
    }

    private static bool Divides(IEnumerable<int> days, SmartPlaylistDurationUnit unit) => days.All(day => day % DaysPerUnit(unit) == 0);

    private static int DaysPerUnit(SmartPlaylistDurationUnit unit) => unit switch
    {
        SmartPlaylistDurationUnit.Weeks => DaysPerWeek,
        SmartPlaylistDurationUnit.Months => DaysPerMonth,
        SmartPlaylistDurationUnit.Years => DaysPerYear,
        _ => 1
    };
}