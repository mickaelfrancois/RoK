namespace Rok.Application.Features.LibraryHealth.Rows;

/// <summary>Flat read-only track row used by the library health analysis.</summary>
public sealed record HealthTrackRow(
    long Id,
    string Title,
    long? ArtistId,
    string? ArtistName,
    long? AlbumId,
    string? AlbumName,
    bool AlbumIsBestOf,
    bool AlbumIsLive,
    bool AlbumIsCompilation,
    bool IsLive,
    long Duration,
    string MusicFile,
    int Bitrate,
    long Size,
    int SampleRate,
    int BitsPerSample,
    int? TrackNumber,
    long? GenreId);