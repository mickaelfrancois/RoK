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
}