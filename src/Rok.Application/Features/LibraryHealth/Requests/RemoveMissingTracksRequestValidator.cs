namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RemoveMissingTracksRequestValidator : Validator<RemoveMissingTracksRequest>
{
    public RemoveMissingTracksRequestValidator()
    {
        Rule(x => x.TrackIds).Must(ids => ids is { Count: > 0 } && ids.All(id => id > 0)).Message("At least one track is required and every id must be positive.");
    }
}