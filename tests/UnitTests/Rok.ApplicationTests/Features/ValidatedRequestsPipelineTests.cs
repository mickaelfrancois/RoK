using CleanArch.DevKit.Mediator;
using CleanArch.DevKit.Mediator.Results;
using CleanArch.DevKit.Mediator.Results.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Rok.Application;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.ListeningEvents;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Search.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features;

public class ValidatedRequestsPipelineTests
{
    private static ServiceProvider BuildProvider()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(Mock.Of<IListeningEventRepository>());
        services.AddSingleton(Mock.Of<IAlbumRepository>());
        services.AddSingleton(Mock.Of<IArtistRepository>());
        services.AddSingleton(Mock.Of<ITrackRepository>());
        services.AddSingleton(Mock.Of<IPlaylistHeaderRepository>());

        return services.BuildServiceProvider();
    }

    private static async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using ServiceProvider provider = BuildProvider();
        IMediator mediator = provider.GetRequiredService<IMediator>();

        return await mediator.Send(request);
    }

    [Fact(DisplayName = "search_with_whitespace_returns_validation_failure_instead_of_throwing")]
    public async Task Search_WithWhitespace_ReturnsValidationFailure()
    {
        // Arrange
        SearchRequest request = new() { Name = "   " };

        // Act
        Result<SearchDto> result = await SendAsync(request);

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "get_tracks_by_playlist_id_zero_returns_validation_failure_instead_of_throwing")]
    public async Task GetTracksByPlaylistId_Zero_ReturnsValidationFailure()
    {
        // Act
        Result<IEnumerable<TrackDto>> result = await SendAsync(new GetTracksByPlaylistIdRequest(0));

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "get_albums_by_artist_id_zero_returns_validation_failure_instead_of_throwing")]
    public async Task GetAlbumsByArtistId_Zero_ReturnsValidationFailure()
    {
        // Act
        Result<IEnumerable<AlbumDto>> result = await SendAsync(new GetAlbumsByArtistIdRequest(0));

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "get_albums_by_genre_id_zero_returns_validation_failure_instead_of_throwing")]
    public async Task GetAlbumsByGenreId_Zero_ReturnsValidationFailure()
    {
        // Act
        Result<IEnumerable<AlbumDto>> result = await SendAsync(new GetAlbumsByGenreIdRequest(0));

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "get_album_listening_stats_zero_returns_validation_failure_instead_of_throwing")]
    public async Task GetAlbumListeningStats_Zero_ReturnsValidationFailure()
    {
        // Act
        Result<ListeningStatsDto> result = await SendAsync(new GetAlbumListeningStatsRequest(0));

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "get_artist_listening_stats_zero_returns_validation_failure_instead_of_throwing")]
    public async Task GetArtistListeningStats_Zero_ReturnsValidationFailure()
    {
        // Act
        Result<ListeningStatsDto> result = await SendAsync(new GetArtistListeningStatsRequest(0));

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "update_playlist_picture_zero_id_returns_validation_failure_instead_of_throwing")]
    public async Task UpdatePlaylistPicture_ZeroId_ReturnsValidationFailure()
    {
        // Act
        Result result = await SendAsync(new UpdatePlaylistPictureRequest { Id = 0, Picture = "pic.png" });

        // Assert
        result.Should().BeFailure().And.HaveError<ValidationError>();
    }
}