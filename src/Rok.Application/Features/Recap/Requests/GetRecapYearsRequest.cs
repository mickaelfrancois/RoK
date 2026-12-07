namespace Rok.Application.Features.Recap.Requests;

/// <summary>Lists the years that have a recap, newest first. Never runs the full computation.</summary>
public sealed record GetRecapYearsRequest : IRequest<Result<IReadOnlyList<RecapYearDto>>>;