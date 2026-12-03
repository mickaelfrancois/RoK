namespace Rok.Application.Features.LibraryHealth.Requests;

public sealed class RemoveMissingPlaylistEntriesRequestValidator : Validator<RemoveMissingPlaylistEntriesRequest>
{
    public RemoveMissingPlaylistEntriesRequestValidator()
    {
        Rule(x => x.PlaylistIds).Must(ids => ids is { Count: > 0 } && ids.All(id => id > 0)).Message("At least one playlist is required and every id must be positive.");
    }
}