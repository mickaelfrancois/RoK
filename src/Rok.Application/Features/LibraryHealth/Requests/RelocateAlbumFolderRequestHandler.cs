using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RelocateAlbumFolderRequestHandler(IAlbumRepository albumRepository, IFileSystem fileSystem) : IRequestHandler<RelocateAlbumFolderRequest, Result>
{
    public async Task<Result> Handle(RelocateAlbumFolderRequest request, CancellationToken cancellationToken)
    {
        if (!fileSystem.DirectoryExists(request.Folder))
        {
            return Result.Fail(new OperationError("album.folder_not_found", $"Folder {request.Folder} does not exist."));
        }

        if (!await albumRepository.UpdateAlbumPathAsync(request.AlbumId, request.Folder))
        {
            return Result.Fail(new NotFoundError("album.not_found", $"Album {request.AlbumId} was not found."));
        }

        return Result.Ok();
    }
}