namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>Resource keys of the smart playlist editor texts. Resolution is left to the ViewModels.</summary>
public static class SmartPlaylistTextKeys
{
    public const string TemplatesTitle = "smartEditorTemplatesTitle";
    public const string KickerNew = "smartEditorKickerNew";
    public const string KickerEdit = "smartEditorKickerEdit";
    public const string NameLabel = "smartEditorNameLabel";
    public const string AddRule = "smartEditorAddRule";
    public const string RemoveRule = "smartEditorRemoveRule";
    public const string NoRules = "smartEditorNoRules";
    public const string NameRulesOr = "smartEditorNameRulesOr";
    public const string Keep = "smartEditorKeep";
    public const string TracksTaking = "smartEditorTracksTaking";
    public const string RefreshOnPlay = "smartEditorRefreshOnPlay";
    public const string AddSelection = "smartEditorAddSelection";
    public const string SelectionName = "smartEditorSelectionName";
    public const string SelectionQuota = "smartEditorSelectionQuota";
    public const string RemoveSelection = "smartEditorRemoveSelection";
    public const string And = "smartEditorAnd";
    public const string PreviewTitle = "smartEditorPreviewTitle";
    public const string PreviewMatching = "smartEditorPreviewMatching";
    public const string PreviewRetained = "smartEditorPreviewRetained";
    public const string PreviewMore = "smartEditorPreviewMore";
    public const string PreviewReroll = "smartEditorPreviewReroll";
    public const string Create = "smartEditorCreate";
    public const string Save = "smartEditorSave";
    public const string Cancel = "smartEditorCancel";
    public const string Unsaved = "smartEditorUnsaved";
    public const string KeepTotalSuffix = "smartEditorKeepTotalSuffix";
    public const string CreateFailed = "smartEditorCreateFailed";
    public const string SaveFailed = "smartEditorSaveFailed";

    public const string DurationMinutes = "smartEditorDurationMinutes";

    public const string DurationHours = "smartEditorDurationHours";
    public const string BackToSimple = "smartEditorBackToSimple";
    public const string BackToSimpleHint = "smartEditorBackToSimpleHint";
    public const string AddSelectionButton = "smartEditorAddSelectionButton";
    public const string TracksUnit = "smartEditorTracksUnit";
    public const string Collapse = "smartEditorCollapse";
    public const string Expand = "smartEditorExpand";
    public const string MixTotal = "smartEditorMixTotal";
    public const string MixSpread = "smartEditorMixSpread";
    public const string SortLead = "smartEditorSortLead";
    public const string GenericOperator = "smartEditorOpGeneric";

    private const string OperatorPrefix = "smartEditorOp";
    private const string ScoreGroup = "Score";
    private const string IntGroup = "Int";
    private const string DayGroup = "Day";
    private const string BoolGroup = "Bool";
    private const string StringGroup = "String";
    private const string YearGroup = "Year";
    private const string DateGroup = "Date";

    private static readonly SmartPlaylistOperator[] ScoreOperators =
    [
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.NotEquals,
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] IntOperators =
    [
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.NotEquals,
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] DayOperators =
    [
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.NotEquals,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] YearOperators =
    [
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] DateOperators =
    [
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] BoolOperators =
    [
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.NotEquals
    ];

    private static readonly SmartPlaylistOperator[] StringOperators =
    [
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.NotEquals,
        SmartPlaylistOperator.Contains,
        SmartPlaylistOperator.NotContains,
        SmartPlaylistOperator.StartsWith,
        SmartPlaylistOperator.EndsWith
    ];

    /// <summary>Key of a field label. One key per entity and field.</summary>
    /// <param name="entity">Entity of the field.</param>
    /// <param name="field">Field.</param>
    /// <returns>The resource key.</returns>
    public static string Field(SmartPlaylistEntity entity, SmartPlaylistField field) => $"smartEditorField{entity}{field}";

    /// <summary>Key of the name of an entity, used to group the fields offered when adding a rule.</summary>
    /// <param name="entity">Entity.</param>
    /// <returns>The resource key.</returns>
    public static string Entity(SmartPlaylistEntity entity) => $"smartEditorEntity{entity}";

    /// <summary>Key of a comparison label. Legacy combinations have a key too. Unknown ones get a generic label.</summary>
    /// <param name="kind">Kind of value the rule holds.</param>
    /// <param name="op">Comparison.</param>
    /// <returns>The resource key.</returns>
    public static string Operator(SmartPlaylistValueKind kind, SmartPlaylistOperator op)
    {
        (string group, SmartPlaylistOperator[] known) = GroupOf(kind);

        if (!known.Contains(op))
            return GenericOperator;

        return OperatorPrefix + group + OperatorName(group, op);
    }

    /// <summary>Key of the label of a yes/no value.</summary>
    /// <param name="value">The boolean value.</param>
    /// <returns>The resource key.</returns>
    public static string BoolValue(bool value) => OperatorPrefix + BoolGroup + (value ? "IsTrue" : "IsFalse");

    /// <summary>Key of a relative duration unit.</summary>
    /// <param name="unit">The unit.</param>
    /// <returns>The resource key.</returns>
    public static string Unit(SmartPlaylistDurationUnit unit) => $"smartEditorUnit{unit}";

    /// <summary>Key of a sort label. Each sort has its own, so two sorts never share a text.</summary>
    /// <param name="sort">The sort.</param>
    /// <returns>The resource key.</returns>
    public static string Sort(SmartPlaylistSelectBy sort) => $"smartEditorSort{sort}";

    /// <summary>Key of a template name.</summary>
    /// <param name="id">Template.</param>
    /// <returns>The resource key.</returns>
    public static string TemplateName(SmartPlaylistTemplateId id) => $"smartEditorTemplate{id}Name";

    /// <summary>Key of a template description.</summary>
    /// <param name="id">Template.</param>
    /// <returns>The resource key.</returns>
    public static string TemplateRule(SmartPlaylistTemplateId id) => $"smartEditorTemplate{id}Rule";

    /// <summary>Key of the placeholder of the token box of an entity.</summary>
    /// <param name="entity">Entity whose names are entered.</param>
    /// <returns>The resource key.</returns>
    public static string TokenPlaceholder(SmartPlaylistEntity entity) => $"smartEditorTokenPlaceholder{entity}";

    /// <summary>Every key the editor can ask for. Each must exist in every language.</summary>
    /// <returns>The keys, without duplicates.</returns>
    public static IReadOnlyList<string> AllKeys()
    {
        SmartPlaylistRuleCatalog catalog = new();

        List<string> keys =
        [
            TemplatesTitle, KickerNew, KickerEdit, NameLabel, AddRule,
            RemoveRule, NoRules, NameRulesOr, Keep, TracksTaking, RefreshOnPlay, AddSelection,
            SelectionName, SelectionQuota, RemoveSelection, And, PreviewTitle, PreviewMatching,
            PreviewRetained, PreviewMore, PreviewReroll, Create, Save, Cancel, Unsaved,
            KeepTotalSuffix, DurationMinutes, DurationHours, BackToSimple, BackToSimpleHint, AddSelectionButton, TracksUnit, Collapse, Expand,
            MixTotal, MixSpread, SortLead, GenericOperator, BoolValue(true), BoolValue(false), CreateFailed, SaveFailed
        ];

        keys.AddRange(catalog.Fields.Select(definition => definition.LabelKey));
        keys.AddRange(catalog.Entities.Select(TokenPlaceholder));
        keys.AddRange(catalog.Entities.Select(Entity));
        keys.AddRange(Enum.GetValues<SmartPlaylistDurationUnit>().Select(Unit));
        keys.AddRange(Enum.GetValues<SmartPlaylistSelectBy>().Select(Sort));
        keys.AddRange(Enum.GetValues<SmartPlaylistTemplateId>().SelectMany(id => new[] { TemplateName(id), TemplateRule(id) }));

        SmartPlaylistValueKind[] kinds =
        [
            SmartPlaylistValueKind.Stars,
            SmartPlaylistValueKind.Number,
            SmartPlaylistValueKind.RelativeDuration,
            SmartPlaylistValueKind.YesNo,
            SmartPlaylistValueKind.Text,
            SmartPlaylistValueKind.Year,
            SmartPlaylistValueKind.CalendarDate
        ];

        foreach (SmartPlaylistValueKind kind in kinds)
        {
            (_, SmartPlaylistOperator[] known) = GroupOf(kind);
            keys.AddRange(known.Select(op => Operator(kind, op)));
        }

        return [.. keys.Distinct()];
    }

    private static (string Group, SmartPlaylistOperator[] Known) GroupOf(SmartPlaylistValueKind kind) => kind switch
    {
        SmartPlaylistValueKind.Stars => (ScoreGroup, ScoreOperators),
        SmartPlaylistValueKind.Number => (IntGroup, IntOperators),
        SmartPlaylistValueKind.RelativeDuration => (DayGroup, DayOperators),
        SmartPlaylistValueKind.YesNo => (BoolGroup, BoolOperators),
        SmartPlaylistValueKind.Year => (YearGroup, YearOperators),
        SmartPlaylistValueKind.CalendarDate => (DateGroup, DateOperators),
        _ => (StringGroup, StringOperators)
    };

    private static string OperatorName(string group, SmartPlaylistOperator op) => (group, op) switch
    {
        (ScoreGroup, SmartPlaylistOperator.GreaterThan) => "AtLeast",
        (StringGroup, SmartPlaylistOperator.Equals) => "OneOf",
        _ => op.ToString()
    };
}