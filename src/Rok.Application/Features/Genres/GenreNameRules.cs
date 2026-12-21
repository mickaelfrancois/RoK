using Rok.Application.Dto;
using Rok.Shared.Extensions;

namespace Rok.Application.Features.Genres;

/// <summary>
/// Pure rules on genre names used by the rename and merge features.
/// </summary>
public static class GenreNameRules
{
    /// <summary>
    /// Returns the name exactly as the import would store it: trimmed, then normalized.
    /// </summary>
    public static string Normalize(string? input)
    {
        return (input ?? string.Empty).Trim().NormalizeIndexedName();
    }

    /// <summary>
    /// Finds another genre that the import would merge with <paramref name="name"/> (same index key).
    /// The genre being renamed never collides.
    /// </summary>
    public static GenreDto? FindCollision(IEnumerable<GenreDto> genres, long genreId, string name)
    {
        string key = name.ToIndexKey();

        foreach (GenreDto genre in genres)
        {
            if (genre.Id == genreId)
                continue;

            if (genre.Name.ToIndexKey() == key)
                return genre;
        }

        return null;
    }

    /// <summary>
    /// True when both names are identical character for character (a case-only difference is a difference).
    /// </summary>
    public static bool IsSameName(string left, string right)
    {
        return string.Equals(left, right, StringComparison.Ordinal);
    }
}