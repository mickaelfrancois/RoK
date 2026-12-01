using System.Text.Json;
using Rok.Application.Features.Playlists.Requests;

namespace Rok.Application.Mapping;

public static class PlaylistHeadeDtoMapping
{
    public static PlaylistHeaderDto Map(PlaylistHeaderEntity entity)
    {
        List<PlaylistGroupDto> groups = (entity.Type == 0 && !string.IsNullOrWhiteSpace(entity.GroupsJson))
            ? (JsonSerializer.Deserialize<List<PlaylistGroupDto>>(entity.GroupsJson) ?? new List<PlaylistGroupDto>())
            : new List<PlaylistGroupDto>();

        return new PlaylistHeaderDto
        {
            Id = entity.Id,
            CreatDate = entity.CreatDate,
            EditDate = entity.EditDate,
            Name = entity.Name,
            Picture = entity.Picture,
            TrackCount = entity.TrackCount,
            Duration = entity.Duration,
            TrackMaximum = entity.TrackMaximum,
            DurationMaximum = entity.DurationMaximum,
            GroupsJson = entity.GroupsJson,
            Type = entity.Type,
            ShuffleOnPlay = entity.ShuffleOnPlay,
            RefreshOnPlay = entity.RefreshOnPlay,
            Groups = groups
        };
    }

    public static PlaylistHeaderEntity Map(CreatePlaylistRequest command)
    {
        return new PlaylistHeaderEntity
        {
            Name = command.Name,
            Picture = command.Picture,
            TrackMaximum = command.TrackMaximum,
            DurationMaximum = command.DurationMaximum,
            GroupsJson = command.Groups is { Count: > 0 } ? JsonSerializer.Serialize(command.Groups) : string.Empty,
            Type = command.Type,
            RefreshOnPlay = command.RefreshOnPlay,
            ShuffleOnPlay = command.ShuffleOnPlay
        };
    }

    public static PlaylistHeaderEntity Map(UpdatePlaylistRequest command)
    {
        return new PlaylistHeaderEntity
        {
            Id = command.Id,
            Name = command.Name,
            Picture = command.Picture,
            TrackCount = command.TrackCount,
            Duration = command.Duration,
            TrackMaximum = command.TrackMaximum,
            DurationMaximum = command.DurationMaximum,
            GroupsJson = command.Groups is { Count: > 0 } ? JsonSerializer.Serialize(command.Groups) : string.Empty,
            Type = command.Type,
            ShuffleOnPlay = command.ShuffleOnPlay,
            RefreshOnPlay = command.RefreshOnPlay
        };
    }

    public static CreatePlaylistRequest Map(PlaylistHeaderDto dto)
    {
        return new CreatePlaylistRequest
        {
            Name = dto.Name,
            Picture = dto.Picture,
            TrackMaximum = dto.TrackMaximum,
            DurationMaximum = dto.DurationMaximum,
            Type = dto.Type,
            RefreshOnPlay = dto.RefreshOnPlay,
            ShuffleOnPlay = dto.ShuffleOnPlay,
            Groups = dto.Groups ?? new List<PlaylistGroupDto>()
        };
    }

    public static UpdatePlaylistRequest MapToUpdatePlaylistRequest(PlaylistHeaderDto dto)
    {
        return new UpdatePlaylistRequest
        {
            Id = dto.Id,
            Name = dto.Name,
            Picture = dto.Picture,
            Duration = dto.Duration,
            TrackCount = dto.TrackCount,
            TrackMaximum = dto.TrackMaximum,
            DurationMaximum = dto.DurationMaximum,
            Type = dto.Type,
            ShuffleOnPlay = dto.ShuffleOnPlay,
            RefreshOnPlay = dto.RefreshOnPlay,
            Groups = dto.Groups ?? new List<PlaylistGroupDto>()
        };
    }
}