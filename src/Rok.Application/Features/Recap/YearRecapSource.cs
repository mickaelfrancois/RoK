using Rok.Application.Features.Insights;

namespace Rok.Application.Features.Recap;

/// <summary>
/// A listening event with the texts and the album year the recap needs. <see cref="ListeningEventSample.PlayedAtLocal"/> is in local time.
/// </summary>
public sealed record RecapListeningEvent(
    ListeningEventSample Sample,
    string TrackTitle,
    string ArtistName,
    string AlbumName,
    int? AlbumYear,
    long? AlbumArtistId);

/// <summary>
/// The raw inputs of <see cref="YearRecapBuilder"/>.
/// </summary>
/// <param name="Events">The events of the period, skipped ones included.</param>
/// <param name="FirstListenByArtist">The local time of the very first listen of each artist, over the whole history.</param>
/// <param name="FirstListenByAlbum">The local time of the very first listen of each album, over the whole history.</param>
/// <param name="AddedTracks">The number of tracks added to the library during the year.</param>
/// <param name="AddedAlbums">The number of albums added to the library during the year.</param>
/// <param name="AddedArtists">The number of artists added to the library during the year.</param>
/// <param name="AddedGenres">The number of genres added to the library during the year.</param>
/// <param name="CreatedPlaylists">The number of playlists created during the year.</param>
/// <param name="PreviousSnapshot">The frozen recap of the previous year, or null.</param>
/// <param name="OlderSnapshots">The frozen recaps older than the previous year.</param>
public sealed record YearRecapSource(
    IReadOnlyList<RecapListeningEvent> Events,
    IReadOnlyDictionary<long, DateTime> FirstListenByArtist,
    IReadOnlyDictionary<long, DateTime> FirstListenByAlbum,
    int AddedTracks,
    int AddedAlbums,
    int AddedArtists,
    int AddedGenres,
    int CreatedPlaylists,
    YearRecapDto? PreviousSnapshot,
    IReadOnlyList<YearRecapDto> OlderSnapshots);