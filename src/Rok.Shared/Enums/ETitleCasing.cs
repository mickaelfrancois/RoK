namespace Rok.Shared.Enums;

/// <summary>
/// Capitalization applied to track titles and album names at display time.
/// Explicit values: the numbers are persisted in the settings file.
/// </summary>
public enum ETitleCasing
{
    /// <summary>The value is displayed exactly as stored in the tags.</summary>
    AsTagged = 0,

    /// <summary>Only the first letter of a segment is capitalized.</summary>
    SentenceCase = 1,

    /// <summary>English title case: major words are capitalized, minor words are not.</summary>
    TitleCase = 2
}