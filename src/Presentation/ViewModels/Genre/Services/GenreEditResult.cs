using Rok.Application.Features.Albums.Edit;

namespace Rok.ViewModels.Genre.Services;

/// <summary>What a genre edit changed in the library.</summary>
/// <param name="Kind">What the edit did.</param>
/// <param name="Write">State, blockers and failures of the file write.</param>
/// <param name="GenreId">Id of the genre that carries the result: the renamed genre, or the genre the other one was merged into.</param>
public sealed record GenreEditResult(EGenreEditKind Kind, AlbumTagWriteOutcome Write, long GenreId);