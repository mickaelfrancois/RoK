using Rok.Application.Dto;
using Rok.Application.Features.Artists.Merge;
using Rok.Shared.Enums;

namespace Rok.Application.Features.SmartPlaylists;

/// <summary>
/// Pure rules on the name filters of smart playlists for one entity, shared by the artist and genre
/// rename and merge features.
/// </summary>
public static class SmartPlaylistNameFilterRules
{
    /// <summary>
    /// Replaces the old name by the new one in the name filters of the entity.
    /// Returns true when at least one filter changed.
    /// </summary>
    public static bool Apply(IEnumerable<PlaylistGroupDto> groups, SmartPlaylistEntity entity, string oldName, string newName)
    {
        if (string.IsNullOrEmpty(oldName))
            return false;

        bool changed = false;

        foreach (PlaylistGroupDto group in groups)
        {
            foreach (PlaylistFilterDto filter in group.Filters)
            {
                if (filter.Entity != entity || filter.Field != SmartPlaylistField.Name || filter.Value is null)
                    continue;

                string? rewritten = Rewrite(filter, oldName, newName);

                if (rewritten is null || rewritten == filter.Value)
                    continue;

                filter.Value = rewritten;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    /// Returns the impact of a merge on a smart playlist, or null when no name filter of the entity designates
    /// the merged or the kept item. The groups are not modified.
    /// </summary>
    public static SmartPlaylistMergeImpact? Describe(long playlistId, string playlistName, IReadOnlyCollection<PlaylistGroupDto> groups, SmartPlaylistEntity entity, string sourceName, string targetName)
    {
        bool designates = groups.SelectMany(g => g.Filters)
            .Where(f => IsNameFilter(f, entity))
            .Any(f => Designates(f, sourceName) || Designates(f, targetName));

        if (!designates)
            return null;

        return new SmartPlaylistMergeImpact(playlistId, playlistName, WouldRewrite(groups, entity, sourceName, targetName));
    }

    private static bool WouldRewrite(IEnumerable<PlaylistGroupDto> groups, SmartPlaylistEntity entity, string sourceName, string targetName)
    {
        List<PlaylistGroupDto> copy = groups
            .Select(g => new PlaylistGroupDto
            {
                Filters = g.Filters.Where(f => IsNameFilter(f, entity)).Select(Clone).ToList(),
            })
            .ToList();

        return Apply(copy, entity, sourceName, targetName);
    }

    private static PlaylistFilterDto Clone(PlaylistFilterDto filter)
    {
        return new PlaylistFilterDto
        {
            Entity = filter.Entity,
            Field = filter.Field,
            FieldType = filter.FieldType,
            Operator = filter.Operator,
            Value = filter.Value,
            Value2 = filter.Value2,
        };
    }

    private static bool IsNameFilter(PlaylistFilterDto filter, SmartPlaylistEntity entity)
    {
        return filter.Entity == entity && filter.Field == SmartPlaylistField.Name && !string.IsNullOrWhiteSpace(filter.Value);
    }

    private static string? Rewrite(PlaylistFilterDto filter, string oldName, string newName)
    {
        string value = filter.Value!;

        switch (filter.Operator)
        {
            case SmartPlaylistOperator.Equals:
            case SmartPlaylistOperator.NotEquals:
                return string.Equals(value.Trim(), oldName, StringComparison.OrdinalIgnoreCase) ? newName : null;

            case SmartPlaylistOperator.Contains:
            case SmartPlaylistOperator.NotContains:
            case SmartPlaylistOperator.StartsWith:
            case SmartPlaylistOperator.EndsWith:
                return value.Contains(oldName, StringComparison.OrdinalIgnoreCase)
                    ? value.Replace(oldName, newName, StringComparison.OrdinalIgnoreCase)
                    : null;

            default:
                return null;
        }
    }

    private static bool Designates(PlaylistFilterDto filter, string name)
    {
        string value = filter.Value!;

        switch (filter.Operator)
        {
            case SmartPlaylistOperator.Equals:
            case SmartPlaylistOperator.NotEquals:
                return string.Equals(value.Trim(), name, StringComparison.OrdinalIgnoreCase);

            case SmartPlaylistOperator.Contains:
            case SmartPlaylistOperator.NotContains:
                return Pattern(value) is { Length: > 0 } contained && name.Contains(contained, StringComparison.OrdinalIgnoreCase);

            case SmartPlaylistOperator.StartsWith:
                return Pattern(value) is { Length: > 0 } prefix && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

            case SmartPlaylistOperator.EndsWith:
                return Pattern(value) is { Length: > 0 } suffix && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

            default:
                return false;
        }
    }

    private static string Pattern(string value)
    {
        return value.Replace("%", string.Empty, StringComparison.Ordinal);
    }
}