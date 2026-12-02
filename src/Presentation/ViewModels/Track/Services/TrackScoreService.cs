using Rok.Application.Features.Tracks.Requests;

namespace Rok.ViewModels.Track.Services;

public class TrackScoreService(IMediator mediator, IMessenger messenger)
{
    public async Task UpdateScoreAsync(long trackId, int score)
    {
        Result<bool> result = await mediator.Send(new UpdateScoreRequest(trackId, score));

        if (result.IsFailure)
            return;

        messenger.Send(new TrackScoreUpdateMessage(trackId, score));
    }
}