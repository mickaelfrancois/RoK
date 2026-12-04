namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// An album whose files the merge rewrites.
/// </summary>
/// <param name="Name">Album name, null for the files without album.</param>
/// <param name="TrackCount">Number of its files that are rewritten.</param>
/// <param name="JoinsExistingAlbum">True when the album is folded into an album of the same name of the kept artist.</param>
public sealed record ArtistMergeUpdatedAlbum(string? Name, int TrackCount, bool JoinsExistingAlbum);