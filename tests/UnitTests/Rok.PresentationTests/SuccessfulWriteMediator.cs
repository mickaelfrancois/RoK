using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;

namespace Rok.PresentationTests;

/// <summary>Builds mediators whose entity writes succeed, since an unconfigured <see cref="FakeMediator"/> answers with a failed result.</summary>
internal static class SuccessfulWriteMediator
{
    public static FakeMediator ForArtists()
    {
        FakeMediator mediator = new();
        mediator.Setup<UpdateArtistRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        mediator.Setup<UpdateArtistFavoriteRequest, Result<bool>>().Returns(Result<bool>.Ok(true));

        return mediator;
    }

    public static FakeMediator ForAlbums()
    {
        FakeMediator mediator = new();
        mediator.Setup<UpdateAlbumRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        mediator.Setup<UpdateAlbumFavoriteRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        mediator.Setup<UpdateAlbumStatisticsRequest, Result<bool>>().Returns(Result<bool>.Ok(true));

        return mediator;
    }
}