namespace Rok.Application.Features.LibraryHealth.Rows;

/// <summary>Flat read-only album row used by the library health analysis.</summary>
public sealed record HealthAlbumRow(
    long Id,
    string Name,
    string AlbumPath,
    int? Year,
    long? GenreId,
    long? ArtistId,
    string? ArtistName,
    int TrackCount = 0);