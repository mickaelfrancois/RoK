namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// A track title found on both artists with a close duration.
/// </summary>
/// <param name="Title">Title of the track of the merged artist.</param>
/// <param name="SourceDuration">Duration in seconds of the track of the merged artist.</param>
/// <param name="TargetDuration">Duration in seconds of the track of the kept artist.</param>
public sealed record ArtistMergeCommonTitle(string Title, long SourceDuration, long TargetDuration);