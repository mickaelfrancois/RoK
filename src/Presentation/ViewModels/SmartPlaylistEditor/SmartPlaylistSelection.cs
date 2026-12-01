namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>One group of a smart playlist: its rules, sort and quota.</summary>
public sealed record SmartPlaylistSelection(
    string Name,
    int Position,
    int TrackCount,
    SmartPlaylistSelectBy SortBy,
    IReadOnlyList<SmartPlaylistRule> Rules);