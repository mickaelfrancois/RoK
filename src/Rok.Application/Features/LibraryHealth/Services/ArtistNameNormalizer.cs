using System.Globalization;
using System.Text;

namespace Rok.Application.Features.LibraryHealth.Services;

/// <summary>Builds a comparison key from an artist name.</summary>
public static class ArtistNameNormalizer
{
    /// <summary>
    /// Lowercases, strips accents, turns the ampersand into "and", drops a leading "the " or a trailing ", the",
    /// then keeps only letters and digits. Returns an empty string when nothing remains.
    /// </summary>
    public static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var text = RemoveAccents(name.Trim().ToLowerInvariant()).Replace("&", " and ").Trim();

        if (text.StartsWith("the ", StringComparison.Ordinal))
        {
            text = text[4..];
        }

        if (text.EndsWith(", the", StringComparison.Ordinal))
        {
            text = text[..^5];
        }

        var builder = new StringBuilder(text.Length);

        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static string RemoveAccents(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}