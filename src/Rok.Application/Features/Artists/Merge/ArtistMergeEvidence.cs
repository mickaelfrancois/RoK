namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// What hints that the two artists of a merge are the same one.
/// </summary>
/// <param name="Likeness">How likely the two artists are the same one.</param>
/// <param name="CommonTitles">Up to five track titles found on both artists, sorted by title.</param>
public sealed record ArtistMergeEvidence(EArtistMergeLikeness Likeness, IReadOnlyList<ArtistMergeCommonTitle> CommonTitles);