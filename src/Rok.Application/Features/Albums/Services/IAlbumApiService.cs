using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;

namespace Rok.Application.Features.Albums.Services;

public interface IAlbumApiService
{
    Task<AlbumApiUpdateResult> GetAndUpdateAlbumDataAsync(AlbumDto album, IAlbumPictureService pictureService, CancellationToken cancellationToken = default);

    /// <summary>
    /// Same as the overload without a connection, reading and writing the database on the given connection.
    /// </summary>
    Task<AlbumApiUpdateResult> GetAndUpdateAlbumDataAsync(AlbumDto album, IAlbumPictureService pictureService, RepositoryConnectionKind kind, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches the album from the API on a user request, ignoring the retry delay; does nothing on a locked album.
    /// </summary>
    Task<AlbumApiUpdateResult> RefreshAlbumDataAsync(AlbumDto album, IAlbumPictureService pictureService, CancellationToken cancellationToken = default);
}