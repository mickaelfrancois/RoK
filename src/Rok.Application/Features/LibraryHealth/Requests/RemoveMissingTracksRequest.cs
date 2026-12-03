namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>
/// Removes from the library the tracks whose file is gone. Each file is checked again: a track whose file is back, or
/// whose top folder is unreachable, is kept.
/// </summary>
/// <param name="TrackIds">The tracks.</param>
public sealed record RemoveMissingTracksRequest(IReadOnlyList<long> TrackIds) : IRequest<Result<int>>;