using Rok.Domain.Enums;

namespace Rok.Application.Features.Scrobbling;

/// <summary>A listen waiting to be sent to one scrobbling service.</summary>
/// <param name="Service">Target service.</param>
/// <param name="Artist">Track artist.</param>
/// <param name="Title">Track title.</param>
/// <param name="Album">Album title, when known.</param>
/// <param name="AlbumArtist">Album artist, when known.</param>
/// <param name="TrackNumber">Track number on the album, when known.</param>
/// <param name="DurationSeconds">Track duration in seconds.</param>
/// <param name="StartedAtUnix">Instant the listen started, in Unix seconds (UTC).</param>
public sealed record ScrobbleEntry(
    EScrobbleService Service,
    string Artist,
    string Title,
    string? Album,
    string? AlbumArtist,
    int? TrackNumber,
    int DurationSeconds,
    long StartedAtUnix);