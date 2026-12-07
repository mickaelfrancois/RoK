using Rok.Application.Features.Albums.Requests;
using Rok.Application.Interfaces.Pictures;

namespace Rok.ViewModels.Recap;

/// <summary>Finds the cover file of an album for the recap displays. A missing album or picture gives null, never an exception.</summary>
internal static class RecapCoverFinder
{
    public static async Task<string?> FindAsync(IMediator mediator, IAlbumPictureService pictureService, ILogger logger, long albumId)
    {
        try
        {
            Result<AlbumDto> album = await mediator.Send(new GetAlbumByIdRequest(albumId));

            if (album.IsFailure || string.IsNullOrEmpty(album.Value.AlbumPath))
                return null;

            return pictureService.PictureExists(album.Value.AlbumPath)
                ? pictureService.GetPictureFilePath(album.Value.AlbumPath)
                : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to find the cover of album {AlbumId}", albumId);
            return null;
        }
    }
}