using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Recap.Requests;

public sealed class GetRecapYearsRequestHandler(IYearRecapRepository recaps, YearRecapComposer composer) : IRequestHandler<GetRecapYearsRequest, Result<IReadOnlyList<RecapYearDto>>>
{
    public async Task<Result<IReadOnlyList<RecapYearDto>>> Handle(GetRecapYearsRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyList<int> frozenYears = await recaps.GetFrozenYearsAsync(cancellationToken);
        List<RecapYearDto> years = frozenYears
            .Where(year => year >= RecapCalendar.FirstRecapYear)
            .Select(year => new RecapYearDto(year, true))
            .ToList();

        RecapPeriod? preview = composer.GetPreviewPeriod();
        int previewYear = preview?.StartLocal.Year ?? 0;

        if (preview is not null && !frozenYears.Contains(previewYear) && await composer.HasEnoughListensAsync(preview))
            years.Add(new RecapYearDto(previewYear, false));

        return Result<IReadOnlyList<RecapYearDto>>.Ok(years.OrderByDescending(y => y.Year).ToList());
    }
}