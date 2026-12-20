using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Artists.Genre;

/// <summary>
/// Everything the database must record when the genre of an artist changes, applied in one transaction.
/// </summary>
/// <param name="ArtistId">Artist whose genre changes.</param>
/// <param name="OldGenreId">Genre of the artist before the change; tracks and albums of the artist at this genre follow.</param>
/// <param name="NewGenreId">Existing genre that takes the artist; <c>null</c> when the genre is created.</param>
/// <param name="NewGenreName">Name of the genre to create; <c>null</c> when an existing genre is used.</param>
/// <param name="PendingWrites">Tracks whose file still has the genre to write; stored in the same transaction.</param>
public sealed record ArtistGenreDbChange(
    long ArtistId,
    long? OldGenreId,
    long? NewGenreId,
    string? NewGenreName,
    IReadOnlyList<PendingTagWrite> PendingWrites);

/// <summary>
/// Final genre of an artist whose genre was changed, a created one included.
/// </summary>
/// <param name="GenreId">Genre of the artist once the change is applied.</param>
public sealed record ArtistGenreApplied(long GenreId);