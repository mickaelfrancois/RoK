using CleanArch.DevKit.Mediator.Results;
using Rok.Application.Errors;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Messages;
using Rok.ViewModels.Track.Services;

namespace Rok.PresentationTests.ViewModels.Track.Services;

public class TrackScoreServiceTests
{
    private readonly FakeMediator _mediator = new();

    private TrackScoreService BuildService() => new(_mediator, new Messenger());

    [Fact(DisplayName = "UpdateScoreAsync should send an UpdateScoreRequest with the provided values")]
    public async Task UpdateScoreAsync_ShouldSendUpdateScoreRequest()
    {
        // Arrange
        TrackScoreService sut = BuildService();

        // Act
        await sut.UpdateScoreAsync(trackId: 42, score: 5);

        // Assert
        UpdateScoreRequest sent = Assert.Single(_mediator.Sent<UpdateScoreRequest>());
        Assert.Equal(42, sent.TrackId);
        Assert.Equal(5, sent.Score);
    }

    [Fact(DisplayName = "update_score_does_not_announce_the_score_when_the_command_fails")]
    public async Task UpdateScoreAsync_CommandFails_DoesNotSendMessage()
    {
        // Arrange
        _mediator.Setup<UpdateScoreRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        IMessenger messenger = new Messenger();
        int received = 0;
        messenger.Subscribe<TrackScoreUpdateMessage>(_ => received++);
        TrackScoreService sut = new(_mediator, messenger);

        // Act
        await sut.UpdateScoreAsync(trackId: 42, score: 5);

        // Assert
        Assert.Equal(0, received);
    }
}