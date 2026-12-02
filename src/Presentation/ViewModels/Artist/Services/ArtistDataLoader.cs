using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Tracks.Requests;
using Rok.ViewModels.Album;
using Rok.ViewModels.Albums.Interfaces;
using Rok.ViewModels.Track;
using Rok.ViewModels.Tracks.Interfaces;

namespace Rok.ViewModels.Artist.Services;

public class ArtistDataLoader(IMediator mediator, IAlbumViewModelFactory albumViewModelFactory, ITrackViewModelFactory trackViewModelFactory, ILogger<ArtistDataLoader> logger)
{
    public async Task<ArtistDto?> LoadArtistAsync(long artistId)
    {
        Result<ArtistDto> resultArtist = await mediator.Send(new GetArtistByIdRequest(artistId));

        if (resultArtist.IsSuccess)
            return resultArtist.Value;

        logger.LogError("Failed to load artist {ArtistId}", artistId);
        return null;
    }

    public async Task<List<AlbumViewModel>> LoadAlbumsAsync(long artistId)
    {
        Result<IEnumerable<AlbumDto>> result = await mediator.Send(new GetAlbumsByArtistIdRequest(artistId));

        if (result.IsFailure)
        {
            logger.LogError("Failed to load albums for artist {ArtistId}", artistId);
            return [];
        }

        return AlbumViewModelMap.CreateViewModels(result.Value.ToList(), albumViewModelFactory);
    }

    public async Task<List<TrackViewModel>> LoadTracksAsync(long artistId)
    {
        Result<IEnumerable<TrackDto>> result = await mediator.Send(new GetTracksByArtistIdRequest(artistId));

        if (result.IsFailure)
        {
            logger.LogError("Failed to load tracks for artist {ArtistId}", artistId);
            return [];
        }

        return TrackViewModelMap.CreateViewModels(result.Value.ToList(), trackViewModelFactory);
    }

    public async Task<ArtistDto?> ReloadArtistAsync(long artistId)
    {
        Result<ArtistDto> artistResult = await mediator.Send(new GetArtistByIdRequest(artistId));
        return artistResult.IsSuccess ? artistResult.Value : null;
    }

    public async Task<ListeningStatsDto> LoadListeningStatsAsync(long artistId)
    {
        Result<ListeningStatsDto> result = await mediator.Send(new GetArtistListeningStatsRequest(artistId));

        if (result.IsFailure)
        {
            logger.LogError("Failed to load listening stats for artist {ArtistId}", artistId);
            return new ListeningStatsDto();
        }

        return result.Value;
    }
}