using System.Globalization;

namespace Rok.Commons;

/// <summary>
/// Computes the width of the row number shown in front of each track of a track list.
/// </summary>
public static class TrackRowIndexWidth
{
    private const double TwoDigitsWidth = 15;

    private const double ExtraDigitWidth = 8;

    /// <summary>
    /// Returns a width large enough for the largest row number of the list, so that every row
    /// of the same list keeps its title aligned and no number is truncated.
    /// </summary>
    /// <param name="largestNumber">Largest number shown in the list.</param>
    public static double For(int largestNumber)
    {
        int digits = Math.Max(1, largestNumber).ToString(CultureInfo.InvariantCulture).Length;

        return TwoDigitsWidth + Math.Max(0, digits - 2) * ExtraDigitWidth;
    }
}