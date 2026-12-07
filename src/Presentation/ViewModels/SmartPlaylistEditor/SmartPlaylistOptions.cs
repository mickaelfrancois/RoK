namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>A comparison offered for a rule, with its localized label.</summary>
/// <param name="Comparison">The comparison and the field type it is stored with.</param>
/// <param name="Label">Localized label.</param>
public sealed record SmartPlaylistOperatorOption(SmartPlaylistComparison Comparison, string Label)
{
    /// <summary>The comparison operator.</summary>
    public SmartPlaylistOperator Operator => Comparison.Operator;

    /// <summary>Numeric identity of the comparison, safe to bind to a selected value.</summary>
    public int Id => Comparison.Id;
}

/// <summary>A sort offered for a selection, with its localized label.</summary>
/// <param name="Sort">The sort.</param>
/// <param name="Label">Localized label.</param>
public sealed record SmartPlaylistSortOption(SmartPlaylistSelectBy Sort, string Label)
{
    /// <summary>Numeric identity of the sort, safe to bind to a selected value.</summary>
    public int Id => (int)Sort;
}

/// <summary>A field offered when adding a rule, with its localized label.</summary>
/// <param name="Definition">Catalog definition of the field.</param>
/// <param name="Label">Localized label.</param>
public sealed record SmartPlaylistFieldOption(SmartPlaylistFieldDefinition Definition, string Label);

/// <summary>The fields of one entity offered when adding a rule, sorted by label.</summary>
/// <param name="Entity">Entity of the fields.</param>
/// <param name="Label">Localized name of the entity.</param>
/// <param name="Fields">Fields of the entity, in alphabetical order of their label.</param>
public sealed record SmartPlaylistFieldGroup(SmartPlaylistEntity Entity, string Label, IReadOnlyList<SmartPlaylistFieldOption> Fields);

/// <summary>A template card shown on the first step, with its localized texts.</summary>
/// <param name="Template">The template.</param>
/// <param name="Name">Localized name.</param>
/// <param name="Description">Localized description of its rule.</param>
public sealed record SmartPlaylistTemplateOption(SmartPlaylistTemplate Template, string Name, string Description)
{
    /// <summary>True for the template that starts without any rule.</summary>
    public bool IsBlank => Template.Id == SmartPlaylistTemplateId.Blank;

    /// <summary>Segoe Fluent glyph drawn in the card.</summary>
    public string Glyph => Template.Id switch
    {
        SmartPlaylistTemplateId.TopRated => "",
        SmartPlaylistTemplateId.Recent => "",
        SmartPlaylistTemplateId.Rediscover => "",
        SmartPlaylistTemplateId.NeverPlayed => "",
        SmartPlaylistTemplateId.MostPlayed => "",
        SmartPlaylistTemplateId.GenreEra => "",
        SmartPlaylistTemplateId.HiddenGems => "",
        SmartPlaylistTemplateId.OnRepeat => "",
        SmartPlaylistTemplateId.FavoriteArtists => "",
        SmartPlaylistTemplateId.Live => "",
        _ => ""
    };
}

/// <summary>A unit offered for a relative date, with its localized label.</summary>
/// <param name="Unit">The unit.</param>
/// <param name="Label">Localized label.</param>
public sealed record SmartPlaylistUnitOption(SmartPlaylistDurationUnit Unit, string Label)
{
    /// <summary>Numeric identity of the unit, safe to bind to a selected value.</summary>
    public int Id => (int)Unit;
}