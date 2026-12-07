using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Recap.Requests;

public sealed class GetYearRecapRequestHandler(IYearRecapRepository recaps, YearRecapComposer composer) : IRequestHandler<GetYearRecapRequest, Result<YearRecapDto>>
{
    public async Task<Result<YearRecapDto>> Handle(GetYearRecapRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyList<int> frozenYears = await recaps.GetFrozenYearsAsync(cancellationToken);

        if (frozenYears.Contains(request.Year))
        {
            YearRecapDto? snapshot = await recaps.GetAsync(request.Year, cancellationToken);

            return snapshot is null
                ? Result<YearRecapDto>.Fail(new NotFoundError("recap.unreadable", $"The frozen recap of {request.Year} cannot be read."))
                : Result<YearRecapDto>.Ok(snapshot);
        }

        RecapPeriod? period = composer.GetPeriod(request.Year);
        if (period is null)
            return Result<YearRecapDto>.Fail(new NotFoundError("recap.not_available", $"No recap is available for {request.Year}."));

        if (!await composer.HasEnoughListensAsync(period))
            return Result<YearRecapDto>.Fail(new NotFoundError("recap.below_threshold", $"{request.Year} has fewer than {RecapCalendar.MinimumListens} listens."));

        YearRecapDto recap = await composer.ComposeAsync(request.Year, period, cancellationToken);
        if (period.IsFinal) await recaps.TryInsertAsync(recap, cancellationToken);

        return Result<YearRecapDto>.Ok(recap);
    }
}