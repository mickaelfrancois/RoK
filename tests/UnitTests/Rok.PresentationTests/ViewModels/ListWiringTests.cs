using Microsoft.Extensions.DependencyInjection;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.Tags.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Messages;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Album;
using Rok.ViewModels.Albums;
using Rok.ViewModels.Albums.Handlers;
using Rok.ViewModels.Albums.Services;
using Rok.ViewModels.Artists;
using Rok.ViewModels.Artists.Handlers;
using Rok.ViewModels.Artists.Services;
using Rok.ViewModels.Tracks;
using Rok.ViewModels.Tracks.Services;

namespace Rok.PresentationTests.ViewModels;

public sealed class ListWiringTests : IDisposable
{
    private readonly ListWiringFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IServiceProvider Services => _fixture.Provider;

    private static LibraryRefreshMessage ScanEndedWithImports() =>
        new() { ProcessState = LibraryRefreshMessage.EState.Stop, Statistics = new ImportStatisticsDto { AlbumsImported = 5 } };

    private void SetUpLibrary(AlbumDto? album = null, ArtistDto? artist = null)
    {
        _fixture.Mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns(new List<GenreDto>());
        _fixture.Mediator.Setup<GetAllTagsRequest, IEnumerable<TagDto>>().Returns(new List<TagDto>());
        _fixture.Mediator.Setup<GetAllAlbumsRequest, IEnumerable<AlbumDto>>().Returns(album is null ? [] : [album]);
        _fixture.Mediator.Setup<GetAllArtistsRequest, IEnumerable<ArtistDto>>().Returns(artist is null ? [] : [artist]);
    }

    private static Result<T> Succeeded<T>(T value) => value;

    private static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        for (int i = 0; i < 100 && !condition(); i++)
            await Task.Delay(20);

        return condition();
    }

    [Fact(DisplayName = "album_update_message_refreshes_the_item_shown_by_the_main_albums_list")]
    public async Task AlbumUpdate_RefreshesMainList()
    {
        // Arrange
        SetUpLibrary(album: new AlbumDto { Id = 1, Name = "Old name" });
        _fixture.Mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Succeeded<AlbumDto>(new AlbumDto { Id = 1, Name = "New name" }));
        AlbumsViewModel sut = Services.GetRequiredService<AlbumsViewModel>();
        await sut.LoadDataAsync(forceReload: true);

        // Act
        _fixture.Messenger.Send(new AlbumUpdateMessage(1, ActionType.Update));

        // Assert
        Assert.True(await WaitUntilAsync(() => sut.ViewModels[0].Album.Name == "New name"));
    }

    [Fact(DisplayName = "artist_update_message_refreshes_the_item_shown_by_the_main_artists_list")]
    public async Task ArtistUpdate_RefreshesMainList()
    {
        // Arrange
        SetUpLibrary(artist: new ArtistDto { Id = 1, Name = "Old name" });
        _fixture.Mediator.Setup<GetArtistByIdRequest, Result<ArtistDto>>().Returns(Succeeded<ArtistDto>(new ArtistDto { Id = 1, Name = "New name" }));
        ArtistsViewModel sut = Services.GetRequiredService<ArtistsViewModel>();
        await sut.LoadDataAsync(forceReload: true);

        // Act
        _fixture.Messenger.Send(new ArtistUpdateMessage(1, ActionType.Update));

        // Assert
        Assert.True(await WaitUntilAsync(() => sut.ViewModels[0].Artist.Name == "New name"));
    }

    [Fact(DisplayName = "search_lists_have_their_own_graph_separate_from_the_main_list_and_from_each_other")]
    public async Task SearchLists_AreIndependent()
    {
        // Arrange
        SetUpLibrary(album: new AlbumDto { Id = 1, Name = "Library album" });
        _fixture.Mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Succeeded<AlbumDto>(new AlbumDto { Id = 7, Name = "Renamed" }));
        AlbumsViewModel main = Services.GetRequiredService<AlbumsViewModel>();
        AlbumsViewModel searchA = Services.GetRequiredKeyedService<AlbumsViewModel>("SearchAlbums");
        AlbumsViewModel searchB = Services.GetRequiredKeyedService<AlbumsViewModel>("SearchAlbums");
        await main.LoadDataAsync(forceReload: true);

        // Act
        searchA.SetData([new AlbumDto { Id = 7, Name = "Found" }]);
        _fixture.Messenger.Send(new AlbumUpdateMessage(7, ActionType.Update));

        // Assert
        Assert.NotSame(searchA, searchB);
        Assert.True(await WaitUntilAsync(() => searchA.ViewModels[0].Album.Name == "Renamed"));
        Assert.Empty(searchB.ViewModels);
        Assert.Equal("Library album", Assert.Single(main.ViewModels).Album.Name);
    }

    [Fact(DisplayName = "one_library_refresh_message_notifies_each_monitor_exactly_once")]
    public void LibraryRefresh_NotifiesEachMonitorOnce()
    {
        // Arrange
        AlbumsDataLoader albumLoader = Services.GetRequiredService<AlbumsDataLoader>();
        ArtistsDataLoader artistLoader = Services.GetRequiredService<ArtistsDataLoader>();
        int[] counts = new int[9];
        List<IDisposable> monitors = [];

        for (int i = 0; i < 3; i++)
        {
            int slot = i * 3;
            AlbumLibraryMonitor albumMonitor = ActivatorUtilities.CreateInstance<AlbumLibraryMonitor>(Services, ActivatorUtilities.CreateInstance<AlbumUpdateMessageHandler>(Services, albumLoader));
            ArtistLibraryMonitor artistMonitor = ActivatorUtilities.CreateInstance<ArtistLibraryMonitor>(Services, ActivatorUtilities.CreateInstance<ArtistUpdateMessageHandler>(Services, artistLoader));
            TrackLibraryMonitor trackMonitor = ActivatorUtilities.CreateInstance<TrackLibraryMonitor>(Services);

            albumMonitor.LibraryRefreshed += (_, _) => counts[slot]++;
            artistMonitor.LibraryRefreshed += (_, _) => counts[slot + 1]++;
            trackMonitor.LibraryRefreshed += (_, _) => counts[slot + 2]++;
            monitors.AddRange([albumMonitor, artistMonitor, trackMonitor]);
        }

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());

        // Assert
        Assert.All(counts, count => Assert.Equal(1, count));
        monitors.ForEach(m => m.Dispose());
    }

    [Fact(DisplayName = "search_list_fed_by_set_data_keeps_its_results_when_a_scan_ends_with_imports")]
    public async Task SearchList_KeepsResultsAfterScan()
    {
        // Arrange
        SetUpLibrary(album: new AlbumDto { Id = 1, Name = "Whole library" });
        AlbumsViewModel sut = Services.GetRequiredKeyedService<AlbumsViewModel>("SearchAlbums");
        sut.SetData([new AlbumDto { Id = 7, Name = "Found" }]);

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());
        await Task.Delay(100);

        // Assert
        Assert.Empty(_fixture.Mediator.Sent<GetAllAlbumsRequest>());
        Assert.Equal("Found", Assert.Single(sut.ViewModels).Album.Name);
    }

    [Fact(DisplayName = "main_list_reloads_the_library_when_a_scan_ends_with_imports")]
    public async Task MainList_ReloadsAfterScan()
    {
        // Arrange
        SetUpLibrary(album: new AlbumDto { Id = 1, Name = "Library album" });
        AlbumsViewModel sut = Services.GetRequiredService<AlbumsViewModel>();
        await sut.LoadDataAsync(forceReload: true);

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());

        // Assert
        Assert.True(await WaitUntilAsync(() => _fixture.Mediator.Sent<GetAllAlbumsRequest>().Count() == 2));
    }

    [Fact(DisplayName = "empty_albums_list_already_loaded_reloads_when_a_scan_ends_with_imports")]
    public async Task EmptyAlbumsList_ReloadsAfterScan()
    {
        // Arrange
        SetUpLibrary();
        AlbumsViewModel sut = Services.GetRequiredService<AlbumsViewModel>();
        await sut.LoadDataAsync(forceReload: false);

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());

        // Assert
        Assert.True(await WaitUntilAsync(() => _fixture.Mediator.Sent<GetAllAlbumsRequest>().Count() == 2));
    }

    [Fact(DisplayName = "empty_artists_list_already_loaded_reloads_when_a_scan_ends_with_imports")]
    public async Task EmptyArtistsList_ReloadsAfterScan()
    {
        // Arrange
        SetUpLibrary();
        ArtistsViewModel sut = Services.GetRequiredService<ArtistsViewModel>();
        await sut.LoadDataAsync(forceReload: false);

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());

        // Assert
        Assert.True(await WaitUntilAsync(() => _fixture.Mediator.Sent<GetAllArtistsRequest>().Count() == 2));
    }

    [Fact(DisplayName = "empty_tracks_list_already_loaded_reloads_when_a_scan_ends_with_imports")]
    public async Task EmptyTracksList_ReloadsAfterScan()
    {
        // Arrange
        SetUpLibrary();
        _fixture.Mediator.Setup<GetAllTracksRequest, IEnumerable<TrackDto>>().Returns(new List<TrackDto>());
        TracksViewModel sut = Services.GetRequiredService<TracksViewModel>();
        await sut.LoadDataAsync(forceReload: false);

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());

        // Assert
        Assert.True(await WaitUntilAsync(() => _fixture.Mediator.Sent<GetAllTracksRequest>().Count() == 2));
    }

    [Fact(DisplayName = "disposed_search_lists_release_every_messenger_subscription")]
    public void DisposedSearchLists_ReleaseSubscriptions()
    {
        // Arrange
        Services.GetRequiredService<LibraryRefreshMessageHandler>();
        Services.GetRequiredService<TagsProvider>();
        int baseline = _fixture.Messenger.ActiveSubscriptions;
        List<IDisposable> searchLists =
        [
            Services.GetRequiredKeyedService<AlbumsViewModel>("SearchAlbums"),
            Services.GetRequiredKeyedService<ArtistsViewModel>("SearchArtists"),
            Services.GetRequiredKeyedService<TracksViewModel>("SearchTracks"),
        ];
        int whileOpen = _fixture.Messenger.ActiveSubscriptions;

        // Act
        searchLists.ForEach(list => list.Dispose());

        // Assert
        Assert.True(whileOpen > baseline);
        Assert.Equal(baseline, _fixture.Messenger.ActiveSubscriptions);
    }

    [Fact(DisplayName = "refresh_handler_notifies_once_whatever_the_number_of_lists_created_and_disposed")]
    public void RefreshHandler_NotifiesOnce()
    {
        // Arrange
        LibraryRefreshMessageHandler handler = Services.GetRequiredService<LibraryRefreshMessageHandler>();
        int notifications = 0;
        handler.LibraryChanged += (_, _) => notifications++;
        List<IDisposable> searchLists =
        [
            Services.GetRequiredKeyedService<AlbumsViewModel>("SearchAlbums"),
            Services.GetRequiredKeyedService<ArtistsViewModel>("SearchArtists"),
            Services.GetRequiredKeyedService<TracksViewModel>("SearchTracks"),
            Services.GetRequiredService<AlbumsViewModel>(),
            Services.GetRequiredService<ArtistsViewModel>(),
            Services.GetRequiredService<TracksViewModel>(),
        ];
        searchLists.Take(3).ToList().ForEach(list => list.Dispose());

        // Act
        _fixture.Messenger.Send(ScanEndedWithImports());

        // Assert
        Assert.Equal(1, notifications);
    }
}