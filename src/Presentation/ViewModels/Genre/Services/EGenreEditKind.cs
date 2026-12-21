namespace Rok.ViewModels.Genre.Services;

/// <summary>What a genre edit did.</summary>
public enum EGenreEditKind
{
    /// <summary>The genre carries a new name; it keeps its id.</summary>
    Renamed,

    /// <summary>The genre was merged into another one and no longer exists.</summary>
    Merged,

    /// <summary>An interrupted write of the genre was finished.</summary>
    Resumed
}