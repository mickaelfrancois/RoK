using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Playlists;
using Rok.Application.Features.Playlists.Requests;

namespace Rok.ViewModels.SmartPlaylistEditor.Services;

/// <summary>Reads and writes smart playlists for the editor. Calls are not synchronized: the editor serializes them on its single database connection.</summary>
public class SmartPlaylistEditorService(
    IMediator mediator,
    IPlaylistService playlistService,
    IMessenger messenger,
    ILogger<SmartPlaylistEditorService> logger)
{
    /// <summary>Loads a stored playlist.</summary>
    /// <param name="playlistId">Playlist to load.</param>
    /// <returns>The playlist, or null when it cannot be read.</returns>
    public async Task<PlaylistHeaderDto?> LoadAsync(long playlistId)
    {
        Result<PlaylistHeaderDto> result = await mediator.Send(new GetPlaylistByIdRequest(playlistId));

        if (result.IsFailure)
        {
            logger.LogError("Failed to load smart playlist {PlaylistId}: {Error}", playlistId, result.Errors[0]);
            return null;
        }

        return result.Value;
    }

    /// <summary>Lists the names of an entity, to suggest when a rule value is typed. Tracks and countries have no suggestions.</summary>
    /// <param name="entity">Entity whose names are listed.</param>
    /// <returns>Distinct names, sorted.</returns>
    public async Task<IReadOnlyList<string>> GetNamesAsync(SmartPlaylistEntity entity)
    {
        IEnumerable<string> names = entity switch
        {
            SmartPlaylistEntity.Artists => (await mediator.Send(new GetAllArtistsRequest())).Select(artist => artist.Name),
            SmartPlaylistEntity.Albums => (await mediator.Send(new GetAllAlbumsRequest())).Select(album => album.Name),
            SmartPlaylistEntity.Genres => (await mediator.Send(new GetAllGenresRequest())).Select(genre => genre.Name),
            _ => []
        };

        return [.. names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Counts the tracks matching the groups, without any limit. Groups are counted one after the other.</summary>
    /// <param name="groups">Groups to count. Each filter must be complete.</param>
    /// <returns>Sum of the counts of the groups.</returns>
    public async Task<int> CountAsync(IEnumerable<PlaylistGroupDto> groups)
    {
        int total = 0;

        foreach (PlaylistGroupDto group in groups)
            total += await mediator.Send(new CountPlaylistTracksRequest { Group = group });

        return total;
    }

    /// <summary>Generates the tracks a playlist with these rules would get.</summary>
    /// <param name="draft">Draft carrying the groups and the limit.</param>
    /// <returns>The generated tracks.</returns>
    public async Task<List<TrackDto>> GeneratePreviewAsync(PlaylistHeaderDto draft)
    {
        PlaylistTracksDto generated = await playlistService.GenerateAsync(draft);

        return generated.Tracks;
    }

    /// <summary>Creates a smart playlist and stores its first tracks.</summary>
    /// <param name="draft">Name, limit, groups and refresh flag of the new playlist.</param>
    /// <param name="tracks">Tracks to store. Nothing is stored when empty.</param>
    /// <returns>The new playlist id, or null on failure.</returns>
    public async Task<long?> CreateAsync(PlaylistHeaderDto draft, IReadOnlyList<TrackDto> tracks)
    {
        CreatePlaylistRequest command = new()
        {
            Type = (int)PlaylistType.Smart,
            Name = draft.Name,
            TrackMaximum = draft.TrackMaximum,
            Groups = draft.Groups,
            RefreshOnPlay = draft.RefreshOnPlay,
            ShuffleOnPlay = false
        };

        Result<long> result = await mediator.Send(command);

        if (result.IsFailure)
        {
            logger.LogError("Failed to create smart playlist: {Error}", result.Errors[0]);
            return null;
        }

        long playlistId = result.Value;

        if (tracks.Count > 0)
            await StoreTracksAsync(playlistId, tracks);

        messenger.Send(new PlaylistUpdatedMessage(playlistId, ActionType.Add));

        return playlistId;
    }

    /// <summary>Saves the editor changes. The statistics, picture and shuffle flag of the stored playlist are kept.</summary>
    /// <param name="persisted">Playlist as loaded.</param>
    /// <param name="draft">Edited name, limit, groups and refresh flag.</param>
    /// <param name="tracks">New tracks, or null to keep the current ones.</param>
    /// <returns>True when the playlist was saved.</returns>
    public async Task<bool> SaveAsync(PlaylistHeaderDto persisted, PlaylistHeaderDto draft, IReadOnlyList<TrackDto>? tracks)
    {
        UpdatePlaylistRequest command = new()
        {
            Id = persisted.Id,
            Name = draft.Name,
            Picture = persisted.Picture,
            TrackCount = tracks?.Count ?? persisted.TrackCount,
            Duration = tracks?.Sum(track => track.Duration) ?? persisted.Duration,
            TrackMaximum = draft.TrackMaximum,
            DurationMaximum = persisted.DurationMaximum,
            Groups = draft.Groups,
            Type = persisted.Type,
            ShuffleOnPlay = persisted.ShuffleOnPlay,
            RefreshOnPlay = draft.RefreshOnPlay
        };

        Result result = await mediator.Send(command);

        if (result.IsFailure)
        {
            logger.LogError("Failed to save smart playlist {PlaylistId}: {Error}", persisted.Id, result.Errors[0]);
            return false;
        }

        if (tracks is not null)
            await StoreTracksAsync(persisted.Id, tracks);

        messenger.Send(new PlaylistUpdatedMessage(persisted.Id, ActionType.Update));

        return true;
    }

    private Task StoreTracksAsync(long playlistId, IReadOnlyList<TrackDto> tracks)
    {
        CreatePlaylistTracksRequest command = new() { PlaylistId = playlistId };
        int position = 1;

        foreach (TrackDto track in tracks)
            command.Tracks.Add(new CreatePlaylistTracksDto { TrackId = track.Id, Position = position++ });

        return mediator.Send(command);
    }
}