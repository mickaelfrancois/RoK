using System.Text.Json;
using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Services.PlayerCommand;
using Rok.Services.PlayerCommand.Api;
using Rok.WebApi.Contracts;

namespace Rok.PresentationTests.Services.PlayerCommand.Api;

public class PlaylistsRouteHandlerTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlayerCommandService> _commandService = new();
    private readonly Mock<ILogger<PlaylistsRouteHandler>> _logger = new();

    private PlaylistsRouteHandler BuildHandler() =>
        new(_mediator, _commandService.Object, action => action(), _logger.Object);

    [Fact(DisplayName = "Listing the playlists should sort them by name, like the desktop list does")]
    public async Task ListPlaylists_ShouldSortByName()
    {
        // Arrange
        List<PlaylistHeaderDto> playlists =
        [
            new() { Id = 3, Name = "Punk's not dead" },
            new() { Id = 7, Name = "Vacances 2017" },
            new() { Id = 1, Name = "Ambiance" }
        ];

        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>().Returns(playlists);

        PlaylistsRouteHandler sut = BuildHandler();

        // Act
        WebApiResult result = await sut.HandleAsync("/api/playlists");

        // Assert
        List<PlaylistSummary>? summaries =
            JsonSerializer.Deserialize(result.Body, RokJsonContext.Default.ListPlaylistSummary);

        Assert.NotNull(summaries);
        Assert.Equal(["Ambiance", "Punk's not dead", "Vacances 2017"], summaries.Select(summary => summary.Name));
    }

    [Fact(DisplayName = "when_the_playlist_tracks_request_fails_then_the_route_answers_400_instead_of_throwing")]
    public async Task ListTracks_ShouldAnswerBadRequest_WhenTheRequestFails()
    {
        // Arrange
        _mediator.Setup<GetTracksByPlaylistIdRequest, Result<IEnumerable<TrackDto>>>()
                 .Returns(Result<IEnumerable<TrackDto>>.Fail(new OperationError("track.failed", "Validation failed")));
        PlaylistsRouteHandler sut = BuildHandler();

        // Act
        WebApiResult result = await sut.HandleAsync("/api/playlists/0/tracks");

        // Assert
        Assert.Equal(400, result.StatusCode);
    }

    [Theory(DisplayName = "HandleAsync should return BadRequest when the playlist identifier is missing")]
    [InlineData("/api/playlists/tracks")]
    [InlineData("/api/playlists/play")]
    public async Task HandleAsync_ShouldReturnBadRequest_WhenPlaylistIdIsMissing(string path)
    {
        // Arrange
        PlaylistsRouteHandler sut = BuildHandler();

        // Act
        WebApiResult result = await sut.HandleAsync(path);

        // Assert
        Assert.Equal(400, result.StatusCode);
    }
}