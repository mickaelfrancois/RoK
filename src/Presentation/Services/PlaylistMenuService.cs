using System.Threading;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Player;

namespace Rok.Services;

public sealed partial class PlaylistMenuService : IPlaylistMenuService, IDisposable
{
    private readonly IMediator _mediator;
    private readonly IMessenger _messenger;
    private readonly IStringResourceProvider _resourceProvider;
    private readonly ILogger<PlaylistMenuService> _logger;
    private readonly IPlayerService _playerService;
    private readonly List<IDisposable> _subscriptions = new();

    public event EventHandler? PlaylistsChanged;

    private IEnumerable<PlaylistMenuItem>? _cachedPlaylistItems;
    private readonly SemaphoreSlim _cacheSemaphore = new(1, 1);


    public PlaylistMenuService(IMediator mediator, IMessenger messenger, IPlayerService playerService, IStringResourceProvider resourceProvider, ILogger<PlaylistMenuService> logger)
    {
        _mediator = mediator;
        _messenger = messenger;
        _playerService = playerService;
        _resourceProvider = resourceProvider;
        _logger = logger;

        _subscriptions.Add(_messenger.Subscribe<PlaylistUpdatedMessage>(_ => OnPlaylistsChanged()));
        _subscriptions.Add(_messenger.Subscribe<PlaylistCreatedMessage>(_ => OnPlaylistsChanged()));
        _subscriptions.Add(_messenger.Subscribe<PlaylistNameUpdatedMessage>(_ => OnPlaylistsChanged()));
        _subscriptions.Add(_messenger.Subscribe<PlaylistDeletedMessage>(_ => OnPlaylistsChanged()));
    }


    public async Task<IEnumerable<PlaylistMenuItem>> GetPlaylistMenuItemsAsync()
    {
        await _cacheSemaphore.WaitAsync();

        try
        {
            if (_cachedPlaylistItems == null)
                return await RefreshCacheAsync();
            else
                return _cachedPlaylistItems;
        }
        finally
        {
            _cacheSemaphore.Release();
        }
    }


    public async Task AddTrackToPlaylistAsync(long playlistId, long trackId)
    {
        try
        {
            Result<long> result = await _mediator.Send(new AddTrackToPlaylistRequest
            {
                PlaylistId = playlistId,
                TrackId = trackId
            });

            if (result.IsSuccess)
            {
                _messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));
                _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add"), Type = NotificationType.Success });

                _logger.LogInformation("Track '{TrackId}' add to playlist '{PlaylistId}'", trackId, playlistId);
            }
            else
            {
                if (result.Errors[0] is ConflictError)
                {
                    _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_duplicate"), Type = NotificationType.Warning });
                    _logger.LogWarning("Track '{TrackId}' already exists in playlist '{PlaylistId}'", trackId, playlistId);
                }
                else
                {
                    _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
                    _logger.LogError("Failed to add track '{TrackId}' to playlist '{PlaylistId}': {Error}", trackId, playlistId, result.Errors[0]);
                }
            }
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add track to playlist");
        }
    }


    public async Task AddAlbumToPlaylistAsync(long playlistId, long albumId)
    {
        try
        {
            Result<long> result = await _mediator.Send(new AddAlbumToPlaylistRequest
            {
                PlaylistId = playlistId,
                AlbumId = albumId
            });

            if (result.IsSuccess)
            {
                _messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));
                _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add"), Type = NotificationType.Success });

                _logger.LogInformation("Album '{AlbumId}' add to playlist '{PlaylistId}'", albumId, playlistId);
            }
            else
            {
                _logger.LogError("Failed to add track '{AlbumId}' to playlist '{PlaylistId}': {Error}", albumId, playlistId, result.Errors[0]);
            }
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add tracks to playlist");
        }
    }


    public async Task AddArtistToPlaylistAsync(long playlistId, long artistId)
    {
        try
        {
            Result<long> result = await _mediator.Send(new AddArtistToPlaylistRequest
            {
                PlaylistId = playlistId,
                ArtistId = artistId
            });

            if (result.IsSuccess)
            {
                _messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Update));
                _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add"), Type = NotificationType.Success });

                _logger.LogInformation("Album '{ArtistId}' add to playlist '{PlaylistId}'", artistId, playlistId);
            }
            else
            {
                _logger.LogError("Failed to add track '{ArtistId}' to playlist '{PlaylistId}': {Error}", artistId, playlistId, result.Errors[0]);
            }
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add tracks to playlist");
        }
    }


    public async Task CreateNewPlaylistWithTrackAsync(string playlistName, long trackId)
    {
        try
        {
            long? playlistId = await CreateClassicPlaylistAsync(playlistName);

            if (playlistId is null)
                return;

            await AddTrackToPlaylistAsync(playlistId.Value, trackId);
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add track to playlist");
        }
    }


    public async Task CreateNewPlaylistWithAlbumAsync(string playlistName, long albumId)
    {
        try
        {
            long? playlistId = await CreateClassicPlaylistAsync(playlistName);

            if (playlistId is null)
                return;

            await AddAlbumToPlaylistAsync(playlistId.Value, albumId);
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add tracks to playlist");
        }
    }


    public async Task CreateNewPlaylistWithArtistAsync(string playlistName, long artistId)
    {
        try
        {
            long? playlistId = await CreateClassicPlaylistAsync(playlistName);

            if (playlistId is null)
                return;

            await AddArtistToPlaylistAsync(playlistId.Value, artistId);
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add tracks to playlist");
        }
    }


    private async Task<long?> CreateClassicPlaylistAsync(string playlistName)
    {
        Result<long> result = await _mediator.Send(new CreatePlaylistRequest() { Name = playlistName, Type = (int)PlaylistType.Classic });

        if (result.IsFailure)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError("Failed to create playlist '{PlaylistName}': {Error}", playlistName, result.Errors[0]);
            return null;
        }

        _messenger.Send(new PlaylistUpdatedMessage(result.Value, ActionType.Add));
        return result.Value;
    }


    public Task AddArtistToCurrentListeningAsync(long artistId)
        => EnqueueAsync(() => LoadArtistTracksAsync(artistId), tracks => _playerService.AddTracksToPlaylist(tracks), "notification_queue_added");

    public Task AddAlbumToCurrentListeningAsync(long albumId)
        => EnqueueAsync(() => LoadAlbumTracksAsync(albumId), tracks => _playerService.AddTracksToPlaylist(tracks), "notification_queue_added");

    public Task AddTrackToCurrentListeningAsync(long trackId)
        => EnqueueAsync(() => LoadTrackAsync(trackId), tracks => _playerService.AddTracksToPlaylist(tracks), "notification_queue_added");

    public Task PlayArtistNextAsync(long artistId)
        => EnqueueAsync(() => LoadArtistTracksAsync(artistId), tracks => _playerService.InsertTracksToPlaylist(tracks), "notification_queue_play_next");

    public Task PlayAlbumNextAsync(long albumId)
        => EnqueueAsync(() => LoadAlbumTracksAsync(albumId), tracks => _playerService.InsertTracksToPlaylist(tracks), "notification_queue_play_next");

    public Task PlayTrackNextAsync(long trackId)
        => EnqueueAsync(() => LoadTrackAsync(trackId), tracks => _playerService.InsertTracksToPlaylist(tracks), "notification_queue_play_next");


    private async Task EnqueueAsync(Func<Task<List<TrackDto>?>> loadTracks, Action<List<TrackDto>> enqueue, string successResourceKey)
    {
        try
        {
            List<TrackDto>? tracks = await loadTracks();
            if (tracks == null)
            {
                _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
                return;
            }

            enqueue(tracks);

            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString(successResourceKey), Type = NotificationType.Success });
        }
        catch (Exception ex)
        {
            _messenger.Send(new ShowNotificationMessage() { Message = _resourceProvider.GetString("notification_playlist_track_add_error"), Type = NotificationType.Error });
            _logger.LogError(ex, "Error while add tracks to current listening");
        }
    }

    private async Task<List<TrackDto>?> LoadArtistTracksAsync(long artistId)
    {
        Result<IEnumerable<TrackDto>> result = await _mediator.Send(new GetTracksByArtistIdRequest(artistId));
        if (result.IsFailure || !result.Value.Any())
        {
            _logger.LogWarning("No tracks found for artist '{ArtistId}'", artistId);
            return null;
        }

        return result.Value.ToList();
    }

    private async Task<List<TrackDto>?> LoadAlbumTracksAsync(long albumId)
    {
        Result<IEnumerable<TrackDto>> result = await _mediator.Send(new GetTracksByAlbumIdRequest(albumId));
        if (result.IsFailure || !result.Value.Any())
        {
            _logger.LogWarning("No tracks found for album '{AlbumId}'", albumId);
            return null;
        }

        return result.Value.ToList();
    }

    private async Task<List<TrackDto>?> LoadTrackAsync(long trackId)
    {
        Result<TrackDto> trackResult = await _mediator.Send(new GetTrackByIdRequest(trackId));
        if (!trackResult.IsSuccess || trackResult.Value == null)
        {
            _logger.LogWarning("No track found for id '{TrackId}'", trackId);
            return null;
        }

        return new List<TrackDto> { trackResult.Value };
    }


    private async Task<IEnumerable<PlaylistMenuItem>> RefreshCacheAsync()
    {
        try
        {
            IEnumerable<PlaylistHeaderDto> playlists = await _mediator.Send(new GetAllPlaylistsRequest() { FilterType = PlaylistType.Classic });

            _cachedPlaylistItems = playlists.Select(p => new PlaylistMenuItem
            {
                Id = p.Id,
                Name = p.Name,
                Icon = "\uE90B" // Icon playlist
            }).ToList();

            return _cachedPlaylistItems;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while getting playlists");
            return _cachedPlaylistItems ?? Enumerable.Empty<PlaylistMenuItem>();
        }
    }


    private void InvalidateCache()
    {
        _cachedPlaylistItems = null;
    }


    private void OnPlaylistsChanged()
    {
        InvalidateCache();
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
    }


    public void Dispose()
    {
        foreach (IDisposable subscription in _subscriptions)
            subscription.Dispose();
        _subscriptions.Clear();

        _cacheSemaphore?.Dispose();
    }
}