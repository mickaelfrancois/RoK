namespace Rok.Application.Features.LibraryHealth.Rows;

/// <summary>Flat read-only artist row used by the library health analysis.</summary>
public sealed record HealthArtistRow(
    long Id,
    string Name,
    string? RenamePendingFrom,
    int TrackCount,
    int AlbumCount);