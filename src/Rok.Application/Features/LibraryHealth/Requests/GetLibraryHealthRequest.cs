namespace Rok.Application.Features.LibraryHealth.Requests;

/// <summary>Runs the read-only library health analysis. Carries no data, so it has no validator.</summary>
public sealed record GetLibraryHealthRequest : IRequest<LibraryHealthReport>;