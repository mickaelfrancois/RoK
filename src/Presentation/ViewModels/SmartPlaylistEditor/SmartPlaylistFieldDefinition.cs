namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>A field a smart playlist rule can filter on, with the comparisons offered for it.</summary>
/// <param name="Entity">Entity the field belongs to.</param>
/// <param name="Field">Filtered field.</param>
/// <param name="FieldType">Storage type written in the filter.</param>
/// <param name="ValueKind">Kind of value entered for the field.</param>
/// <param name="Operators">Comparisons offered, default first.</param>
public sealed record SmartPlaylistFieldDefinition(
    SmartPlaylistEntity Entity,
    SmartPlaylistField Field,
    SmartPlaylistFieldType FieldType,
    SmartPlaylistValueKind ValueKind,
    IReadOnlyList<SmartPlaylistOperator> Operators)
{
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
}