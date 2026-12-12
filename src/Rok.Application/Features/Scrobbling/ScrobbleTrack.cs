namespace Rok.Application.Features.Scrobbling;

/// <summary>Track metadata sent with a "now playing" notification.</summary>
/// <param name="Artist">Track artist.</param>
/// <param name="Title">Track title.</param>
/// <param name="Album">Album title, when known.</param>
/// <param name="AlbumArtist">Album artist, when known.</param>
/// <param name="TrackNumber">Track number on the album, when known.</param>
/// <param name="DurationSeconds">Track duration in seconds.</param>
public sealed record ScrobbleTrack(
    string Artist,
    string Title,
    string? Album,
    string? AlbumArtist,
    int? TrackNumber,
    int DurationSeconds);