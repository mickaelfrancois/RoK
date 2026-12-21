using Rok.Application.Dto;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.SmartPlaylists;
using Rok.Shared.Enums;

namespace Rok.Application.Features.Genres.Merge;

/// <summary>
/// Pure rules on smart playlist criteria when a genre is renamed or merged into another one.
/// </summary>
public static class SmartPlaylistGenreRewrite
{
    /// <summary>
    /// Replaces the old genre name by the new one in the genre name filters.
    /// Returns true when at least one filter changed.
    /// </summary>
    public static bool Apply(IEnumerable<PlaylistGroupDto> groups, string oldName, string newName)
    {
        return SmartPlaylistNameFilterRules.Apply(groups, SmartPlaylistEntity.Genres, oldName, newName);
    }

    /// <summary>
    /// Returns the impact of the change on a smart playlist, or null when no genre name filter designates
    /// the old or the new genre. The groups are not modified.
    /// </summary>
    public static SmartPlaylistMergeImpact? Describe(long playlistId, string playlistName, IReadOnlyCollection<PlaylistGroupDto> groups, string sourceName, string targetName)
    {
        return SmartPlaylistNameFilterRules.Describe(playlistId, playlistName, groups, SmartPlaylistEntity.Genres, sourceName, targetName);
    }
}