using Rok.Application.Features.Artists.Genre;

namespace Rok.Application.Interfaces.Repositories;

public interface IArtistGenreEditRepository
{
    /// <summary>
    /// In one transaction: creates the missing genre, stores the genre of the artist, moves the tracks of the artist that have the old
    /// genre (and their listening history) and the albums of the artist that have it, stores the pending tag writes and recomputes the
    /// counters of the genres involved. Everything is rolled back on failure.
    /// </summary>
    Task<ArtistGenreApplied> ApplyAsync(ArtistGenreDbChange change, CancellationToken cancellationToken = default);
}