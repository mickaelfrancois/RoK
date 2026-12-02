using Rok.Application.Dto.MusicDataApi;

namespace Rok.Application.Interfaces;

public interface IMusicDataApiService
{
    /// <summary>
    /// Gets an artist from the API. <c>IsDefinitive</c> is <c>true</c> when the answer is final (data, cached answer or "not found")
    /// and <c>false</c> after a transient failure (API inactive, offline, timeout, rate limit, busy limiter).
    /// </summary>
    Task<(MusicDataArtistDto? Value, bool IsDefinitive)> GetArtistAsync(string artistName, string? musicBrainzId);

    /// <summary>
    /// Gets an album from the API. <c>IsDefinitive</c> has the same meaning as in <see cref="GetArtistAsync"/>.
    /// </summary>
    Task<(MusicDataAlbumDto? Value, bool IsDefinitive)> GetAlbumAsync(string albumName, string artistName, string? musicBrainzId, string? artistMusicBrainzId);

    /// <summary>
    /// Gets the lyrics of a track from the API. <c>IsDefinitive</c> has the same meaning as in <see cref="GetArtistAsync"/>.
    /// </summary>
    Task<(MusicDataLyricsDto? Value, bool IsDefinitive)> GetLyricsAsync(string artistName, string albumName, string title, long duration);

    Task DownloadArtistPictureAsync(MusicDataArtistDto artist, string artistFile, CancellationToken cancellationToken);

    Task DownloadArtistBackdropsAsync(MusicDataArtistDto artist, string artistFolder, CancellationToken cancellationToken);

    Task DownloadCoverAsync(MusicDataAlbumDto album, string coverFile, CancellationToken cancellationToken);

    bool IsApiRetryAllowed(DateTime? lastAttempt);
}