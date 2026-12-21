using Rok.Application.Dto;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.SmartPlaylists;
using Rok.Shared.Enums;

namespace Rok.Application.Features.Artists.Merge;

/// <summary>
/// Pure rules on smart playlist criteria when two artists are merged.
/// </summary>
public static class SmartPlaylistArtistMerge
{
    /// <summary>
    /// Replaces the merged artist's name by the kept artist's name in the artist name filters.
    /// Returns true when at least one filter changed.
    /// </summary>
    public static bool Apply(IEnumerable<PlaylistGroupDto> groups, string sourceName, string targetName)
    {
        return SmartPlaylistArtistRename.Apply(groups, sourceName, targetName);
    }

    /// <summary>
    /// Returns the impact of the merge on a smart playlist, or null when no artist name filter designates
    /// the merged or the kept artist. The groups are not modified.
    /// </summary>
    public static SmartPlaylistMergeImpact? Describe(long playlistId, string playlistName, IReadOnlyCollection<PlaylistGroupDto> groups, string sourceName, string targetName)
    {
        return SmartPlaylistNameFilterRules.Describe(playlistId, playlistName, groups, SmartPlaylistEntity.Artists, sourceName, targetName);
    }
}