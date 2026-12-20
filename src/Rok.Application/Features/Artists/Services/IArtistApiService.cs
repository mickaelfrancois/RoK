using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;

namespace Rok.Application.Features.Artists.Services;

public interface IArtistApiService
{
    Task<ArtistApiUpdateResult> GetAndUpdateArtistDataAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, CancellationToken cancellationToken = default);

    /// <summary>
    /// Same as the overload without a connection kind, reading and writing the database on the given connection.
    /// </summary>
    Task<ArtistApiUpdateResult> GetAndUpdateArtistDataAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, RepositoryConnectionKind kind, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches the API data on demand: skips the retry delay, fills only the empty fields and downloads the missing pictures.
    /// Returns <see cref="ArtistApiUpdateResult.None"/> without any call when the artist is locked.
    /// </summary>
    Task<ArtistApiUpdateResult> RefreshArtistDataAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, CancellationToken cancellationToken = default);
}