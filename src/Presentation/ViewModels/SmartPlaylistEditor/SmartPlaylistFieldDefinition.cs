namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>A field a smart playlist rule can filter on, with the comparisons offered for it.</summary>
/// <param name="Entity">Entity the field belongs to.</param>
/// <param name="Field">Filtered field.</param>
/// <param name="FieldType">Storage type written in the filter.</param>
/// <param name="ValueKind">Kind of value entered for the field.</param>
/// <param name="Operators">Comparisons offered on <paramref name="FieldType"/>, default first.</param>
public sealed record SmartPlaylistFieldDefinition(
    SmartPlaylistEntity Entity,
    SmartPlaylistField Field,
    SmartPlaylistFieldType FieldType,
    SmartPlaylistValueKind ValueKind,
    IReadOnlyList<SmartPlaylistOperator> Operators)
{
    /// <summary>Comparisons offered after <see cref="Operators"/> and stored with another field type, such as a calendar date on a relative date field.</summary>
    public IReadOnlyList<SmartPlaylistComparison> ExtraComparisons { get; init; } = [];

    /// <summary>Every comparison offered, default first.</summary>
    public IReadOnlyList<SmartPlaylistComparison> Comparisons =>
        [.. Operators.Select(op => new SmartPlaylistComparison(FieldType, op)), .. ExtraComparisons];

    /// <summary>Resource key of the field label.</summary>
    public string LabelKey => SmartPlaylistTextKeys.Field(Entity, Field);

    /// <summary>Kind of value entered with the given comparison. Several names combine only with "is one of".</summary>
    /// <param name="op">Selected comparison.</param>
    /// <returns>The value kind.</returns>
    public SmartPlaylistValueKind ValueKindFor(SmartPlaylistOperator op)
    {
        if (ValueKind == SmartPlaylistValueKind.Text && op == SmartPlaylistOperator.Equals)
            return SmartPlaylistValueKind.Tokens;

        return ValueKind;
    }

    /// <summary>Kind of value entered with the given comparison, stored with the given field type.</summary>
    /// <param name="fieldType">Field type the comparison is stored with.</param>
    /// <param name="op">Selected comparison.</param>
    /// <returns>The value kind.</returns>
    public SmartPlaylistValueKind ValueKindFor(SmartPlaylistFieldType fieldType, SmartPlaylistOperator op) => fieldType switch
    {
        SmartPlaylistFieldType.Year => SmartPlaylistValueKind.Year,
        SmartPlaylistFieldType.Date => SmartPlaylistValueKind.CalendarDate,
        _ => ValueKindFor(op)
    };
}

/// <summary>A comparison offered for a rule, with the field type its filter is stored with.</summary>
/// <param name="FieldType">Field type written in the filter.</param>
/// <param name="Operator">Comparison.</param>
public readonly record struct SmartPlaylistComparison(SmartPlaylistFieldType FieldType, SmartPlaylistOperator Operator)
{
    private const int DateIdOffset = 100;
    private const int YearIdOffset = 200;

    /// <summary>Numeric identity, unique among the comparisons of a field. A comparison that is not a calendar one keeps its operator as identity.</summary>
    public int Id => FieldType switch
    {
        SmartPlaylistFieldType.Date => DateIdOffset + (int)Operator,
        SmartPlaylistFieldType.Year => YearIdOffset + (int)Operator,
        _ => (int)Operator
    };
}