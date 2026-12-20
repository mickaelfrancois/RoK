using Rok.Application.Features.Artists.Rename;

namespace Rok.Application.Features.Artists.Genre;

/// <summary>
/// What a genre change of an artist would do, shown before the user confirms.
/// </summary>
/// <param name="ArtistId">Id of the artist.</param>
/// <param name="OldGenre">Genre of the artist before the change.</param>
/// <param name="NewGenre">Genre the artist will carry.</param>
/// <param name="CreatesGenre">True when the new genre does not exist yet and is created.</param>
/// <param name="FileCount">Number of files that receive the genre.</param>
/// <param name="GenreTrackCount">Tracks of the artist that carry the old genre and take the new one.</param>
/// <param name="GenreKeptCount">Tracks of the artist that carry another genre and keep it.</param>
/// <param name="Blockers">Reasons the change cannot start. Empty when it can.</param>
public sealed record ArtistGenreEditPreview(
    long ArtistId,
    string OldGenre,
    string NewGenre,
    bool CreatesGenre,
    int FileCount,
    int GenreTrackCount,
    int GenreKeptCount,
    IReadOnlyList<ArtistRenameBlocker> Blockers);