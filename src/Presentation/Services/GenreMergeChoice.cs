namespace Rok.Services;

/// <summary>A genre the user can pick to merge another genre into.</summary>
/// <param name="Id">Id of the genre.</param>
/// <param name="Name">Name of the genre.</param>
public sealed record GenreMergeChoice(long Id, string Name);