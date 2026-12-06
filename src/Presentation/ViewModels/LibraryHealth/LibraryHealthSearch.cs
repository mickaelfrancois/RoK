using System.Globalization;

namespace Rok.ViewModels.LibraryHealth;

/// <summary>The text search of the library health lists: case and accents are ignored, so "beyonce" finds "Beyoncé".</summary>
public static class LibraryHealthSearch
{
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    /// <summary>Tells whether one of the fields contains the search text.</summary>
    /// <param name="search">The search text, already trimmed and not empty.</param>
    /// <param name="fields">The texts of the row; null or empty ones are skipped.</param>
    /// <returns>True when a field contains the search text.</returns>
    public static bool Matches(string search, params ReadOnlySpan<string?> fields)
    {
        var compare = CultureInfo.InvariantCulture.CompareInfo;

        foreach (var field in fields)
        {
            if (!string.IsNullOrEmpty(field) && compare.IndexOf(field, search, Options) >= 0)
                return true;
        }

        return false;
    }
}