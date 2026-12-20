namespace Rok.Services;

/// <summary>The lists the artist edit dialog offers: the countries to pick and the genre names to suggest.</summary>
/// <param name="Countries">The countries, in the order shown.</param>
/// <param name="Genres">The names of the existing genres.</param>
public sealed record ArtistEditSuggestions(IReadOnlyList<CountryDto> Countries, IReadOnlyList<string> Genres)
{
    /// <summary>Gets suggestions that hold nothing.</summary>
    public static ArtistEditSuggestions None { get; } = new([], []);
}