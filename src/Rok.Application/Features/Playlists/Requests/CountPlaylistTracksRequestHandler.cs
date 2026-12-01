using Rok.Application.Interfaces.Repositories;

namespace Rok.Application.Features.Playlists.Requests;

/// <summary>
/// Counts the tracks matching the filters of a smart playlist group, without any limit.
/// </summary>
public class CountPlaylistTracksRequest : IRequest<int>
{
    public required PlaylistGroupDto Group { get; set; }
}

public class CountPlaylistTracksRequestHandler(IPlaylistTrackGenerateRepository _repository) : IRequestHandler<CountPlaylistTracksRequest, int>
{
    public Task<int> Handle(CountPlaylistTracksRequest request, CancellationToken cancellationToken)
    {
        return _repository.CountMatchingAsync(request.Group);
    }
}