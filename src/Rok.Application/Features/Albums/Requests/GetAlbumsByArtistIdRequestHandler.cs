using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Interfaces.Entities;

namespace Rok.Application.Features.Albums.Requests;

public class GetAlbumsByArtistIdRequest(long artistId) : IRequest<Result<IEnumerable<AlbumDto>>>
{
    public long ArtistId { get; } = artistId;
}

public sealed class GetAlbumsByArtistIdRequestValidator : Validator<GetAlbumsByArtistIdRequest>
{
    public GetAlbumsByArtistIdRequestValidator()
    {
        Rule(x => x.ArtistId).GreaterThan(0L);
    }
}


public class GetAlbumsByArtistIdRequestHandler(IAlbumRepository _albumRepository) : IRequestHandler<GetAlbumsByArtistIdRequest, Result<IEnumerable<AlbumDto>>>
{
    public async Task<Result<IEnumerable<AlbumDto>>> Handle(GetAlbumsByArtistIdRequest query, CancellationToken cancellationToken)
    {
        IEnumerable<IAlbumEntity> albums = await _albumRepository.GetByArtistIdAsync(query.ArtistId);

        return Result<IEnumerable<AlbumDto>>.Ok(albums.Select(a => AlbumMapping.ToDto(a)));
    }
}