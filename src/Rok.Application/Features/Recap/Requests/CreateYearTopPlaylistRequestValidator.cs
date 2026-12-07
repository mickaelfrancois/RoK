namespace Rok.Application.Features.Recap.Requests;

public sealed class CreateYearTopPlaylistRequestValidator : Validator<CreateYearTopPlaylistRequest>
{
    public CreateYearTopPlaylistRequestValidator()
    {
        Rule(x => x.Year).Must(year => year >= RecapCalendar.FirstRecapYear).Message($"The year must be {RecapCalendar.FirstRecapYear} or later.");
        Rule(x => x.Name).Must(name => !string.IsNullOrWhiteSpace(name)).Message("The playlist name is required.");
    }
}