using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Features.Tracks.Services;
using Rok.Application.Interfaces;
using Rok.Application.Messages;
using Rok.Application.Player;
using Rok.Services;
using Rok.ViewModels.Track;
using Rok.ViewModels.Track.Services;
using Rok.ViewModels.Tracks.Interfaces;
using Rok.ViewModels.Tracks.Services;

namespace Rok.PresentationTests.ViewModels.Tracks.Services;

public sealed class TracksDataLoaderTests : IDisposable
{
    private readonly CountingMessenger _messenger = new();
    private readonly FakeMediator _mediator = new();
    private readonly ServiceProvider _provider;

    public TracksDataLoaderTests()
    {
        ServiceCollection services = new();
        services.AddSingleton<IMessenger>(_messenger);
        services.AddSingleton<ITrackScoreRegistry, TrackScoreRegistry>();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>());
        services.AddSingleton(Placeholder<TrackDetailDataLoader>());
        services.AddSingleton(Placeholder<TrackLyricsService>());
        services.AddSingleton(Placeholder<TrackScoreService>());
        services.AddSingleton(Placeholder<TrackEditService>());
        services.AddSingleton(Placeholder<TrackNavigationService>());
        services.AddSingleton(Mock.Of<IBackdropLoader>());
        services.AddSingleton(Mock.Of<IPlaylistMenuService>());
        services.AddSingleton(Mock.Of<IDialogService>());
        services.AddSingleton(Mock.Of<IPlayerService>());
        services.AddSingleton(Mock.Of<IAppOptions>());
        services.AddSingleton(Mock.Of<ITitleCasingService>());
        services.AddTransient<TrackViewModel>();
        services.AddTransient<ITrackViewModelFactory, TrackViewModelFactory>();
        _provider = services.BuildServiceProvider();

        _mediator.Setup<GetAllTracksRequest, IEnumerable<TrackDto>>()
                 .Returns(new List<TrackDto> { new() { Id = 7 } });
    }

    public void Dispose() => _provider.Dispose();

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private TracksDataLoader CreateLoader()
        => new(_mediator, _provider.GetRequiredService<ITrackViewModelFactory>(), NullLogger<TracksDataLoader>.Instance);

    [Fact(DisplayName = "reloading_tracks_disposes_the_previous_rows")]
    public async Task LoadTracksAsync_Twice_DisposesPreviousRows()
    {
        // Arrange
        TracksDataLoader loader = CreateLoader();
        await loader.LoadTracksAsync();
        TrackViewModel previous = loader.ViewModels[0];

        _mediator.Setup<GetAllTracksRequest, IEnumerable<TrackDto>>()
                 .Returns(new List<TrackDto> { new() { Id = 7 } });

        // Act
        await loader.LoadTracksAsync();
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        TrackViewModel current = loader.ViewModels[0];
        Assert.NotSame(previous, current);
        Assert.NotEqual(4, previous.Score);
        Assert.Equal(4, current.Score);
    }

    [Fact(DisplayName = "set_tracks_disposes_the_previous_rows")]
    public void SetTracks_Twice_DisposesPreviousRows()
    {
        // Arrange
        TracksDataLoader loader = CreateLoader();
        loader.SetTracks([new TrackDto { Id = 7 }]);
        TrackViewModel previous = loader.ViewModels[0];

        // Act
        loader.SetTracks([new TrackDto { Id = 7 }]);
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        TrackViewModel current = loader.ViewModels[0];
        Assert.NotSame(previous, current);
        Assert.NotEqual(4, previous.Score);
        Assert.Equal(4, current.Score);
    }

    [Fact(DisplayName = "clear_disposes_the_rows_then_empties_the_list")]
    public async Task Clear_DisposesRowsThenEmptiesList()
    {
        // Arrange
        TracksDataLoader loader = CreateLoader();
        await loader.LoadTracksAsync();
        TrackViewModel row = loader.ViewModels[0];
        ITrackScoreRegistry registry = _provider.GetRequiredService<ITrackScoreRegistry>();

        // Act
        loader.Clear();
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Empty(loader.ViewModels);
        Assert.NotEqual(4, row.Score);
        Assert.Equal(0, registry.EntryCount);
    }
}