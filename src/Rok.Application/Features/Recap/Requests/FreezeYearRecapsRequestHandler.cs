using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Recap.Requests;

public sealed class FreezeYearRecapsRequestHandler(IYearRecapRepository recaps, YearRecapComposer composer) : IRequestHandler<FreezeYearRecapsRequest, Result<int>>
{
    public async Task<Result<int>> Handle(FreezeYearRecapsRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyList<int> frozenYears = await recaps.GetFrozenYearsAsync(cancellationToken);
        int frozen = 0;

        foreach (int year in composer.GetYearsToFreeze(frozenYears))
        {
            RecapPeriod? period = composer.GetPeriod(year);
            if (period is null || !await composer.HasEnoughListensAsync(period)) continue;

            YearRecapDto recap = await composer.ComposeAsync(year, period, cancellationToken);
            if (await recaps.TryInsertAsync(recap, cancellationToken)) frozen++;
        }

        return Result<int>.Ok(frozen);
    }
}