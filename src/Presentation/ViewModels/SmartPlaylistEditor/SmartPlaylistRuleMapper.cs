namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>Converts stored groups and filters to editor selections and rules, and back, without loss.</summary>
public sealed class SmartPlaylistRuleMapper
{
    /// <summary>Reads stored groups as selections.</summary>
    /// <param name="groups">Stored groups.</param>
    /// <returns>One selection per group, in the same order.</returns>
    public IReadOnlyList<SmartPlaylistSelection> FromGroups(IEnumerable<PlaylistGroupDto> groups) =>
    [
        .. groups.Select(group => new SmartPlaylistSelection(group.Name, group.Position, group.TrackCount, group.SortBy, FromFilters(group.Filters)))
    ];

    /// <summary>Writes selections back as stored groups.</summary>
    /// <param name="selections">Selections to write.</param>
    /// <returns>New group objects.</returns>
    public List<PlaylistGroupDto> ToGroups(IEnumerable<SmartPlaylistSelection> selections) =>
    [
        .. selections.Select(selection => new PlaylistGroupDto
        {
            Name = selection.Name,
            Position = selection.Position,
            TrackCount = selection.TrackCount,
            SortBy = selection.SortBy,
            Filters = ToFilters(selection.Rules)
        })
    ];

    /// <summary>Reads filters as rules. Name filters "is" on the same entity form one token rule at their first place.</summary>
    /// <param name="filters">Stored filters.</param>
    /// <returns>The rules.</returns>
    public IReadOnlyList<SmartPlaylistRule> FromFilters(IEnumerable<PlaylistFilterDto> filters)
    {
        List<SmartPlaylistRule> rules = [];
        List<List<string>?> tokens = [];
        Dictionary<(SmartPlaylistEntity, SmartPlaylistFieldType, string?), int> tokenRules = [];

        foreach (PlaylistFilterDto filter in filters)
        {
            if (!IsTokenFilter(filter))
            {
                rules.Add(ToRule(filter));
                tokens.Add(null);
                continue;
            }

            (SmartPlaylistEntity, SmartPlaylistFieldType, string?) key = (filter.Entity, filter.FieldType, filter.Value2);

            if (tokenRules.TryGetValue(key, out int index))
            {
                tokens[index]!.Add(filter.Value!);
                continue;
            }

            tokenRules[key] = rules.Count;
            rules.Add(ToRule(filter));
            tokens.Add([filter.Value!]);
        }

        return [.. rules.Select((rule, index) => tokens[index] is null ? rule : rule with { Tokens = tokens[index]!, Value = null })];
    }

    /// <summary>Writes rules back as filters. A token rule gives one "is" filter per token.</summary>
    /// <param name="rules">Rules to write.</param>
    /// <returns>New filter objects.</returns>
    public List<PlaylistFilterDto> ToFilters(IEnumerable<SmartPlaylistRule> rules) =>
    [
        .. rules.SelectMany(rule => rule.IsTokenRule
            ? rule.Tokens.Select(token => ToFilter(rule, SmartPlaylistOperator.Equals, token))
            : [ToFilter(rule, rule.Operator, rule.Value)])
    ];

    private static bool IsTokenFilter(PlaylistFilterDto filter) =>
        filter.Field == SmartPlaylistField.Name
        && filter.Operator == SmartPlaylistOperator.Equals
        && !string.IsNullOrEmpty(filter.Value);

    private static SmartPlaylistRule ToRule(PlaylistFilterDto filter) => new()
    {
        Entity = filter.Entity,
        Field = filter.Field,
        FieldType = filter.FieldType,
        Operator = filter.Operator,
        Value = filter.Value,
        Value2 = filter.Value2
    };

    private static PlaylistFilterDto ToFilter(SmartPlaylistRule rule, SmartPlaylistOperator op, string? value) => new()
    {
        Entity = rule.Entity,
        Field = rule.Field,
        FieldType = rule.FieldType,
        Operator = op,
        Value = value,
        Value2 = rule.Value2
    };
}