namespace Rok.Application.Features.Recap;

/// <summary>A year that has a recap: frozen (final) or the December preview of the running year.</summary>
/// <param name="Year">The year of the recap.</param>
/// <param name="IsFinal">True for a frozen recap, false for the preview.</param>
public sealed record RecapYearDto(int Year, bool IsFinal);