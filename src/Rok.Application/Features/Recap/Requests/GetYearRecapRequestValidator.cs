namespace Rok.Application.Features.Recap.Requests;

public sealed class GetYearRecapRequestValidator : Validator<GetYearRecapRequest>
{
    public GetYearRecapRequestValidator()
    {
        Rule(x => x.Year).Must(year => year >= RecapCalendar.FirstRecapYear).Message($"The year must be {RecapCalendar.FirstRecapYear} or later.");
    }
}