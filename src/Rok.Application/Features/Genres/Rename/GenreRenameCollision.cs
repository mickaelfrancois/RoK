namespace Rok.Application.Features.Genres.Rename;

/// <summary>
/// Another genre the new name would be merged with.
/// </summary>
/// <param name="GenreId">Id of the existing genre, to propose a merge with it.</param>
/// <param name="Name">Name of the existing genre.</param>
/// <param name="TrackCount">Number of tracks of the existing genre.</param>
public sealed record GenreRenameCollision(long GenreId, string Name, int TrackCount);