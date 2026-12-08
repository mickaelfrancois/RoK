namespace Rok.Application.Messages;

/// <summary>Sent when the recap page shows the recap of a year.</summary>
/// <param name="Year">The recap year.</param>
/// <param name="IsFinal">True for the final recap, false for the preview of the running year.</param>
public record YearRecapViewedMessage(int Year, bool IsFinal);