using Microsoft.Extensions.Logging;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Shared;

namespace Rok.Application.Features.Artists.Services;

public class ArtistApiService(
    IMediator mediator,
    IMusicDataApiService musicDataApiService,
    ILogger<ArtistApiService> logger) : IArtistApiService
{
    public Task<ArtistApiUpdateResult> GetAndUpdateArtistDataAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, CancellationToken cancellationToken = default)
    {
        return GetAndUpdateArtistDataAsync(artist, pictureService, backdropPicture, RepositoryConnectionKind.Foreground, cancellationToken);
    }

    public async Task<ArtistApiUpdateResult> GetAndUpdateArtistDataAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, RepositoryConnectionKind kind, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(artist.Name))
            return ArtistApiUpdateResult.None;

        if (!musicDataApiService.IsApiRetryAllowed(artist.GetMetaDataLastAttempt))
            return ArtistApiUpdateResult.None;

        return await FetchAndApplyAsync(artist, pictureService, backdropPicture, kind, cancellationToken);
    }

    public async Task<ArtistApiUpdateResult> RefreshArtistDataAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(artist.Name))
            return ArtistApiUpdateResult.None;

        if (artist.IsLock)
            return ArtistApiUpdateResult.None;

        return await FetchAndApplyAsync(artist, pictureService, backdropPicture, RepositoryConnectionKind.Foreground, cancellationToken);
    }

    private async Task<ArtistApiUpdateResult> FetchAndApplyAsync(ArtistDto artist, IArtistPictureService pictureService, IBackdropPicture backdropPicture, RepositoryConnectionKind kind, CancellationToken cancellationToken)
    {
        (MusicDataArtistDto? artistApi, bool isDefinitive) = await musicDataApiService.GetArtistAsync(artist.Name, artist.MusicBrainzID);

        if (isDefinitive)
        {
            await mediator.Send(new UpdateArtistGetMetaDataLastAttemptRequest(artist.Id) { Kind = kind }, cancellationToken);
            artist.GetMetaDataLastAttempt = DateTime.UtcNow;
        }

        if (artistApi == null)
            return ArtistApiUpdateResult.None;

        if (string.IsNullOrEmpty(artistApi.MusicBrainzID))
            return ArtistApiUpdateResult.None;

        bool pictureDownloaded = await DownloadPictureIfNeededAsync(artist, artistApi, pictureService, cancellationToken);
        bool backdropsDownloaded = await DownloadBackdropsIfNeededAsync(artist, artistApi, backdropPicture, cancellationToken);

        bool dataUpdated = false;
        if (!artist.IsLock)
            dataUpdated = await UpdateArtistDataIfNeededAsync(artist, artistApi, kind);

        return new ArtistApiUpdateResult(dataUpdated, pictureDownloaded, backdropsDownloaded);
    }

    private async Task<bool> DownloadPictureIfNeededAsync(ArtistDto artist, MusicDataArtistDto artistApi, IArtistPictureService pictureService, CancellationToken cancellationToken)
    {
        if (pictureService.PictureExists(artist.Name))
            return false;

        if (string.IsNullOrWhiteSpace(artistApi.PictureUrl))
            return false;

        string picturePath = pictureService.GetPictureFilePath(artist.Name);

        await musicDataApiService.DownloadArtistPictureAsync(artistApi, picturePath, cancellationToken);

        return pictureService.PictureExists(artist.Name);
    }

    private async Task<bool> DownloadBackdropsIfNeededAsync(ArtistDto artist, MusicDataArtistDto artistApi, IBackdropPicture backdropPicture, CancellationToken cancellationToken)
    {
        if (backdropPicture.HasBackdrops(artist.Name))
            return false;

        string backdropFolder = backdropPicture.GetArtistPictureFolder(artist.Name);

        await musicDataApiService.DownloadArtistBackdropsAsync(artistApi, backdropFolder, cancellationToken);

        return backdropPicture.HasBackdrops(artist.Name);
    }

    private async Task<bool> UpdateArtistDataIfNeededAsync(ArtistDto artist, MusicDataArtistDto artistApi, RepositoryConnectionKind kind)
    {
        UpdateArtistRequest command = new() { Id = artist.Id, Kind = kind };

        if (!BuildPatch(command, artist, artistApi))
            return false;

        logger.LogTrace("Patch artist '{Name}' with API data.", artist.Name);

        await mediator.Send(command);

        return true;
    }

    private static bool BuildPatch(UpdateArtistRequest command, ArtistDto artist, MusicDataArtistDto artistApi)
    {
        bool hasChanges = false;

        hasChanges |= FillIfEmpty(command.MusicBrainzID, artist.MusicBrainzID, artistApi.MusicBrainzID);
        hasChanges |= FillIfEmpty(command.BornYear, artist.BornYear, artistApi.BeginYear);
        hasChanges |= FillIfEmpty(command.DiedYear, artist.DiedYear, artistApi.EndYear);
        hasChanges |= FillIfEmpty(command.Biography, artist.Biography, artistApi.Biography);

        hasChanges |= FillIfEmpty(command.AllMusicUrl, artist.AllMusicUrl, artistApi.AllMusic);
        hasChanges |= FillIfEmpty(command.WikipediaUrl, artist.WikipediaUrl, artistApi.Wikipedia);
        hasChanges |= FillIfEmpty(command.OfficialSiteUrl, artist.OfficialSiteUrl, artistApi.Website);
        hasChanges |= FillIfEmpty(command.FacebookUrl, artist.FacebookUrl, artistApi.Facebook);
        hasChanges |= FillIfEmpty(command.TwitterUrl, artist.TwitterUrl, artistApi.Twitter);
        hasChanges |= FillIfEmpty(command.FlickrUrl, artist.FlickrUrl, artistApi.Flickr);
        hasChanges |= FillIfEmpty(command.InstagramUrl, artist.InstagramUrl, artistApi.Instagram);
        hasChanges |= FillIfEmpty(command.TiktokUrl, artist.TiktokUrl, artistApi.TikTok);
        hasChanges |= FillIfEmpty(command.ThreadsUrl, artist.ThreadsUrl, artistApi.Threads);
        hasChanges |= FillIfEmpty(command.SongkickUrl, artist.SongkickUrl, artistApi.SongKick);
        hasChanges |= FillIfEmpty(command.SoundcloudUrl, artist.SoundcloudUrl, artistApi.SoundCloud);
        hasChanges |= FillIfEmpty(command.ImdbUrl, artist.ImdbUrl, artistApi.Imdb);
        hasChanges |= FillIfEmpty(command.LastFmUrl, artist.LastFmUrl, artistApi.LastFM);
        hasChanges |= FillIfEmpty(command.DiscogsUrl, artist.DiscogsUrl, artistApi.Discogs);
        hasChanges |= FillIfEmpty(command.BandsintownUrl, artist.BandsintownUrl, artistApi.Bandsintown);
        hasChanges |= FillIfEmpty(command.YoutubeUrl, artist.YoutubeUrl, artistApi.Youtube);
        hasChanges |= FillIfEmpty(command.AudioDbID, artist.AudioDbID, artistApi.AudioDbID);

        return hasChanges;
    }

    private static bool FillIfEmpty(PatchField<string?> field, string? current, string? api)
    {
        if (string.IsNullOrWhiteSpace(api) || !string.IsNullOrWhiteSpace(current))
            return false;

        field.Set(api);

        return true;
    }

    private static bool FillIfEmpty(PatchField<int?> field, int? current, int? api)
    {
        if (!api.HasValue || current.HasValue)
            return false;

        field.Set(api);

        return true;
    }
}