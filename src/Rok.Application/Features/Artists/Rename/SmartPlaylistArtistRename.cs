using Rok.Application.Dto;
using Rok.Application.Features.SmartPlaylists;
using Rok.Shared.Enums;

namespace Rok.Application.Features.Artists.Rename;

/// <summary>
/// Pure rewrite of smart playlist criteria when an artist is renamed.
/// </summary>
public static class SmartPlaylistArtistRename
{
    /// <summary>
    /// Replaces the old artist name by the new one in the artist name filters.
    /// Returns true when at least one filter changed.
    /// </summary>
    public static bool Apply(IEnumerable<PlaylistGroupDto> groups, string oldName, string newName)
    {
        return SmartPlaylistNameFilterRules.Apply(groups, SmartPlaylistEntity.Artists, oldName, newName);
    }
}