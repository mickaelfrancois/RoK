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

    private static int DaysPerUnit(SmartPlaylistDurationUnit unit) => unit switch
    {
        SmartPlaylistDurationUnit.Weeks => DaysPerWeek,
        SmartPlaylistDurationUnit.Months => DaysPerMonth,
        SmartPlaylistDurationUnit.Years => DaysPerYear,
        _ => 1
    };
}