namespace Rok.Pages.OptionsSections;

/// <summary>One open source library of the credits: its name and the people or license behind it.</summary>
/// <param name="Name">The library name.</param>
/// <param name="Authors">The authors, and the license when it matters. Empty when there is nothing to add.</param>
public sealed record LibraryCreditRow(string Name, string Authors);