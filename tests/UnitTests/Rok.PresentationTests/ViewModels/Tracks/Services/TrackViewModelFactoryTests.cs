using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists.PlaylistMenu;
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

public sealed class TrackViewModelFactoryTests : IDisposable
{
    private readonly CountingMessenger _messenger = new();
    private readonly ServiceProvider _provider;

    public TrackViewModelFactoryTests()
    {
        ServiceCollection services = new();
        services.AddSingleton<IMessenger>(_messenger);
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
    }

    public void Dispose() => _provider.Dispose();

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference CreateAndForgetRow()
    {
        ITrackViewModelFactory factory = _provider.GetRequiredService<ITrackViewModelFactory>();
        TrackViewModel row = factory.Create();
        row.SetData(new TrackDto { Id = 7 });

        return new WeakReference(row);
    }

    private static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    [Fact(DisplayName = "a_row_that_nobody_disposes_is_released_once_no_list_holds_it")]
    public void Create_RowNeverDisposed_IsCollected()
    {
        // Arrange
        WeakReference row = CreateAndForgetRow();

        // Act
        CollectGarbage();

        // Assert
        Assert.False(row.IsAlive);
    }

    [Fact(DisplayName = "the_score_subscription_of_a_released_row_is_removed_at_the_next_score_message")]
    public void Create_RowCollected_SubscriptionRemovedOnNextMessage()
    {
        // Arrange
        CreateAndForgetRow();
        CollectGarbage();

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Equal(0, _messenger.ActiveSubscriptions);
    }

    [Fact(DisplayName = "a_row_still_held_receives_the_score_update_of_its_track")]
    public void Create_RowAlive_ReceivesScoreUpdate()
    {
        // Arrange
        TrackViewModel row = _provider.GetRequiredService<ITrackViewModelFactory>().Create();
        row.SetData(new TrackDto { Id = 7 });
        CollectGarbage();

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Equal(4, row.Score);
        Assert.Equal(1, _messenger.ActiveSubscriptions);
    }

    [Fact(DisplayName = "disposing_a_row_releases_its_score_subscription")]
    public void Dispose_Row_ReleasesSubscription()
    {
        // Arrange
        ITrackViewModelFactory factory = _provider.GetRequiredService<ITrackViewModelFactory>();

        // Act
        using (factory.Create())
        {
            Assert.Equal(1, _messenger.ActiveSubscriptions);
        }

        // Assert
        Assert.Equal(0, _messenger.ActiveSubscriptions);
    }
}