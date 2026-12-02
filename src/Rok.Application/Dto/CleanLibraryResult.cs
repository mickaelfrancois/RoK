namespace Rok.Application.Dto;

/// <summary>
/// Identifiers of the albums, artists and genres that lost tracks during the library clean.
/// </summary>
/// <param name="AlbumIds">The albums that lost tracks.</param>
/// <param name="ArtistIds">The artists that lost tracks.</param>
/// <param name="GenreIds">The genres that lost tracks.</param>
public record CleanLibraryResult(IReadOnlyCollection<long> AlbumIds, IReadOnlyCollection<long> ArtistIds, IReadOnlyCollection<long> GenreIds)
{
    public static CleanLibraryResult Empty { get; } = new([], [], []);
}