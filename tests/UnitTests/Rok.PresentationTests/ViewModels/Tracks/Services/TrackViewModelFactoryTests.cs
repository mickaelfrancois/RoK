using System.Reflection;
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
using Rok.Mapping;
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
        services.AddSingleton<ITrackScoreRegistry, TrackScoreRegistry>();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>());
        services.AddSingleton(Placeholder<TrackDetailDataLoader>());
        services.AddSingleton(Placeholder<TrackLyricsService>());
        services.AddTransient(_ => Placeholder<TrackScoreService>());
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

    [Fact(DisplayName = "creating_many_rows_keeps_a_single_score_subscription")]
    public void Create_ManyRows_KeepsASingleSubscription()
    {
        // Arrange
        ITrackViewModelFactory factory = _provider.GetRequiredService<ITrackViewModelFactory>();
        List<TrackDto> tracks = Enumerable.Range(1, 500).Select(id => new TrackDto { Id = id }).ToList();

        // Act
        List<TrackViewModel> rows = TrackViewModelMap.CreateViewModels(tracks, factory);

        // Assert
        Assert.Equal(500, rows.Count);
        Assert.Equal(1, _messenger.ActiveSubscriptions);
    }

    [Fact(DisplayName = "a_row_still_held_receives_the_score_update_of_its_track")]
    public void Create_RowAlive_ReceivesScoreUpdate()
    {
        // Arrange
        TrackViewModel row = _provider.GetRequiredService<ITrackViewModelFactory>().Create();
        row.SetData(new TrackDto { Id = 7 });
        List<string?> changed = [];
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        CollectGarbage();

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Equal(4, row.Score);
        Assert.Contains(nameof(TrackViewModel.Score), changed);
    }

    [Fact(DisplayName = "rows_created_through_the_shared_list_mapping_receive_the_score")]
    public void CreateViewModels_Rows_ReceiveScoreUpdate()
    {
        // Arrange
        ITrackViewModelFactory factory = _provider.GetRequiredService<ITrackViewModelFactory>();
        List<TrackViewModel> rows = TrackViewModelMap.CreateViewModels([new TrackDto { Id = 7 }, new TrackDto { Id = 8 }], factory);

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(8, 5));

        // Assert
        Assert.Equal(5, rows[1].Score);
        Assert.Equal(-1, rows[0].Score);
    }

    [Fact(DisplayName = "a_row_whose_track_changes_follows_its_new_id")]
    public void SetData_TrackIdChanges_FollowsNewId()
    {
        // Arrange
        TrackViewModel row = _provider.GetRequiredService<ITrackViewModelFactory>().Create();
        row.SetData(new TrackDto { Id = 7 });
        row.SetData(new TrackDto { Id = 8 });

        // Act
        _messenger.Send(new TrackScoreUpdateMessage(7, 4));
        _messenger.Send(new TrackScoreUpdateMessage(8, 3));

        // Assert
        Assert.Equal(3, row.Score);
    }

    [Fact(DisplayName = "disposing_a_row_unregisters_it")]
    public void Dispose_Row_UnregistersIt()
    {
        // Arrange
        ITrackScoreRegistry registry = _provider.GetRequiredService<ITrackScoreRegistry>();
        TrackViewModel row;

        // Act
        using (row = _provider.GetRequiredService<ITrackViewModelFactory>().Create())
        {
            row.SetData(new TrackDto { Id = 7 });
            Assert.Equal(1, registry.EntryCount);
        }

        _messenger.Send(new TrackScoreUpdateMessage(7, 4));

        // Assert
        Assert.Equal(-1, row.Score);
        Assert.Equal(0, registry.EntryCount);
    }

    [Fact(DisplayName = "rows_of_one_factory_share_the_stateless_row_services")]
    public void Create_TwoRowsOfOneFactory_ShareRowServices()
    {
        // Arrange
        ITrackViewModelFactory factory = _provider.GetRequiredService<ITrackViewModelFactory>();

        // Act
        TrackViewModel first = factory.Create();
        TrackViewModel second = factory.Create();

        // Assert
        Assert.NotSame(first, second);
        Assert.Same(ScoreServiceOf(first), ScoreServiceOf(second));
    }

    [Fact(DisplayName = "rows_of_two_factories_are_independent")]
    public void Create_TwoFactories_RowsAreIndependent()
    {
        // Arrange
        ITrackViewModelFactory first = _provider.GetRequiredService<ITrackViewModelFactory>();
        ITrackViewModelFactory second = _provider.GetRequiredService<ITrackViewModelFactory>();

        // Act
        TrackViewModel rowOfFirst = first.Create();
        TrackViewModel rowOfSecond = second.Create();

        // Assert
        Assert.NotSame(first, second);
        Assert.NotSame(rowOfFirst, rowOfSecond);
        Assert.NotSame(ScoreServiceOf(rowOfFirst), ScoreServiceOf(rowOfSecond));
    }

    [Fact(DisplayName = "rows_built_by_the_cached_factory_stay_fully_wired")]
    public void Create_CachedFactory_RowStaysWired()
    {
        // Arrange
        ITrackScoreRegistry registry = _provider.GetRequiredService<ITrackScoreRegistry>();
        ITrackViewModelFactory factory = _provider.GetRequiredService<ITrackViewModelFactory>();
        factory.Create();
        TrackViewModel row;
        int scoreWhileAlive;

        // Act
        using (row = factory.Create())
        {
            row.SetData(new TrackDto { Id = 7 });
            _messenger.Send(new TrackScoreUpdateMessage(7, 4));
            scoreWhileAlive = row.Score;
        }

        _messenger.Send(new TrackScoreUpdateMessage(7, 2));

        // Assert
        Assert.Equal(4, scoreWhileAlive);
        Assert.Equal(4, row.Score);
        Assert.Equal(0, registry.EntryCount);
    }

    private static TrackScoreService ScoreServiceOf(TrackViewModel row)
    {
        FieldInfo field = typeof(TrackViewModel).GetField("_scoreService", BindingFlags.Instance | BindingFlags.NonPublic)!;

        return (TrackScoreService)field.GetValue(row)!;
    }
}