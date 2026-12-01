namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>One rule of a selection. Values are kept exactly as stored in the filters.</summary>
public sealed record SmartPlaylistRule
{
    public required SmartPlaylistEntity Entity { get; init; }

    public required SmartPlaylistField Field { get; init; }

    public required SmartPlaylistFieldType FieldType { get; init; }

    public required SmartPlaylistOperator Operator { get; init; }

    public string? Value { get; init; }

    public string? Value2 { get; init; }

    /// <summary>Values of a "is one of" name rule. One filter per token is written back.</summary>
    public IReadOnlyList<string> Tokens { get; init; } = [];

    public bool IsTokenRule => Tokens.Count > 0;
}