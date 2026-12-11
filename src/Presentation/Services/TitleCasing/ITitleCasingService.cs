namespace Rok.Services;

/// <summary>
/// Gives the capitalization mode used to display track titles and album names, and applies it.
/// Display only: stored values are never changed.
/// </summary>
public interface ITitleCasingService
{
    /// <summary>
    /// Gets the effective mode: the user's choice, otherwise derived from the UI language.
    /// </summary>
    ETitleCasing Mode { get; }

    /// <summary>
    /// Returns <paramref name="value"/> capitalized according to <see cref="Mode"/>; an empty string for <c>null</c>.
    /// </summary>
    string Apply(string? value);

    /// <summary>
    /// Recomputes <see cref="Mode"/> after an option or language change and sends
    /// <see cref="TitleCasingChanged"/> when it differs. Call it on the UI thread.
    /// </summary>
    void Refresh();
}