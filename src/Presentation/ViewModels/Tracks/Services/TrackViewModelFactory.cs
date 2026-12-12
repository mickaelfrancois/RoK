using Rok.Application.Features.Tracks.Services;
using Rok.ViewModels.Track;
using Rok.ViewModels.Track.Services;
using Rok.ViewModels.Tracks.Interfaces;

namespace Rok.ViewModels.Tracks.Services;

/// <summary>
/// Builds <see cref="TrackViewModel"/> rows. The five row services hold no per-track state (they only wrap singletons),
/// so one set is resolved per factory and shared by every row it creates.
/// </summary>
public class TrackViewModelFactory : ITrackViewModelFactory
{
    private static readonly ObjectFactory RowFactory = ActivatorUtilities.CreateFactory(
        typeof(TrackViewModel),
        [typeof(TrackDetailDataLoader), typeof(TrackLyricsService), typeof(TrackScoreService), typeof(TrackEditService), typeof(TrackNavigationService)]);

    private readonly IServiceProvider _serviceProvider;
    private readonly Lazy<object?[]> _sharedServices;

    public TrackViewModelFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _sharedServices = new Lazy<object?[]>(ResolveSharedServices);
    }

    public TrackViewModel Create()
    {
        return (TrackViewModel)RowFactory(_serviceProvider, _sharedServices.Value);
    }

    private object?[] ResolveSharedServices()
    {
        return
        [
            _serviceProvider.GetRequiredService<TrackDetailDataLoader>(),
            _serviceProvider.GetRequiredService<TrackLyricsService>(),
            _serviceProvider.GetRequiredService<TrackScoreService>(),
            _serviceProvider.GetRequiredService<TrackEditService>(),
            _serviceProvider.GetRequiredService<TrackNavigationService>(),
        ];
    }
}