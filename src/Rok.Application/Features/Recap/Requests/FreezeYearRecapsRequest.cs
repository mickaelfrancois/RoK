namespace Rok.Application.Features.Recap.Requests;

/// <summary>Freezes the final recap of every past year that has none yet and enough listens. The result is the number of years frozen.</summary>
public sealed record FreezeYearRecapsRequest : IRequest<Result<int>>;