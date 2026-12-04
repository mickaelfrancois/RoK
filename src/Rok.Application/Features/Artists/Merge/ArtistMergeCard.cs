namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// One of the two artists of a merge, as shown side by side before the user confirms.
/// </summary>
/// <param name="Id">Id of the artist.</param>
/// <param name="Name">Name of the artist.</param>
/// <param name="MusicBrainzId">MusicBrainz id of the artist, when known.</param>
/// <param name="Style">Genre of the artist, when known.</param>
/// <param name="Country">Display name of the country of the artist, when known.</param>
/// <param name="FormedYear">Year the band was formed, when known.</param>
/// <param name="BornYear">Year the artist was born, when known.</param>
/// <param name="DiedYear">Year the artist died, when known.</param>
/// <param name="Biography">Full biography of the artist, when known.</param>
/// <param name="TrackCount">Number of tracks of the artist in the library.</param>
/// <param name="AlbumCount">Number of distinct albums of these tracks.</param>
/// <param name="AlbumNames">Up to three album names, the ones with the most tracks of the artist first, then by name.</param>
/// <param name="IsEnriched">Whether the artist has a MusicBrainz id or a biography.</param>
public sealed record ArtistMergeCard(
    long Id,
    string Name,
    string? MusicBrainzId,
    string? Style,
    string? Country,
    int? FormedYear,
    int? BornYear,
    int? DiedYear,
    string? Biography,
    int TrackCount,
    int AlbumCount,
    IReadOnlyList<string> AlbumNames,
    bool IsEnriched);