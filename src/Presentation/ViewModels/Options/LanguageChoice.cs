namespace Rok.ViewModels.Options;

/// <summary>One entry of the language list: the stored code and the text shown.</summary>
/// <param name="Code"><c>System</c> or a language tag such as <c>fr-FR</c>.</param>
/// <param name="Label">The text shown to the user.</param>
public sealed record LanguageChoice(string Code, string Label);