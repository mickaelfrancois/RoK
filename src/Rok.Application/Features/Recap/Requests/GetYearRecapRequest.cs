namespace Rok.Application.Features.Recap.Requests;

/// <summary>Gets the recap of a year: the frozen snapshot, the December preview, or a safety-net freeze of a past year.</summary>
/// <param name="Year">The year, at least <see cref="RecapCalendar.FirstRecapYear"/>.</param>
public sealed record GetYearRecapRequest(int Year) : IRequest<Result<YearRecapDto>>;