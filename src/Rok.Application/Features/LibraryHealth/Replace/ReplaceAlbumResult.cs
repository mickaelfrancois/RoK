namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>Outcome of the replacement of one album.</summary>
/// <param name="Applied">Whether the files and the database were changed.</param>
/// <param name="Warnings">Problems left after the database commit, which need a manual action.</param>
/// <param name="Error">Why nothing was changed, when <paramref name="Applied"/> is false.</param>
public sealed record ReplaceAlbumResult(bool Applied, IReadOnlyList<string> Warnings, string? Error);