namespace Rok.Application.Features.Genres.Merge;

/// <summary>
/// Pure remap of a saved genre filter list when a genre is merged into another one.
/// </summary>
public static class GenreFilterRemap
{
    /// <summary>
    /// Replaces the source id by the target id in the list itself, without duplicate.
    /// Returns true when the list changed.
    /// </summary>
    public static bool Apply(List<long> ids, long sourceId, long targetId)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (sourceId == targetId || !ids.Contains(sourceId))
            return false;

        List<long> remapped = [];

        foreach (long id in ids)
        {
            long mapped = id == sourceId ? targetId : id;

            if (!remapped.Contains(mapped))
                remapped.Add(mapped);
        }

        ids.Clear();
        ids.AddRange(remapped);

        return true;
    }
}