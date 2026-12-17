using Rok.Application.Interfaces.Repositories;

namespace Rok.Services;

public class HaloTempoProvider(ITrackAnalysisRepository repository, ILogger<HaloTempoProvider> logger) : IHaloTempoProvider
{
    public async Task<TimeSpan> GetHalfPeriodAsync(long trackId, CancellationToken ct)
    {
        if (trackId <= 0)
            return HaloTempoPolicy.DefaultHalfPeriod;

        try
        {
            // The repository opens its connection synchronously: keep the read off the UI thread.
            var analysis = await Task.Run(() => repository.GetAsync(trackId, ct), ct);

            return HaloTempoPolicy.GetHalfPeriod(analysis?.Bpm, analysis?.BpmConfidence);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the tempo of track {TrackId}, using the default halo rhythm", trackId);

            return HaloTempoPolicy.DefaultHalfPeriod;
        }
    }
}