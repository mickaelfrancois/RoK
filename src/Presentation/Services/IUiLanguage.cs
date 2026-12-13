namespace Rok.Services;

/// <summary>Applies the display language chosen in the options to the running app.</summary>
public interface IUiLanguage
{
    /// <summary>Sets the language override; <c>null</c> follows the Windows language.</summary>
    /// <param name="language">A language tag such as <c>fr-FR</c>, or <c>null</c>.</param>
    void Apply(string? language);
}