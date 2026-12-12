using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Features.Tracks.Services;
using Rok.Application.Interfaces;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Services;
using Rok.Shared.Enums;
using Rok.ViewModels.Track;
using Rok.ViewModels.Track.Services;
using ResourceLoader = Windows.ApplicationModel.Resources.ResourceLoader;

namespace Rok.PresentationTests.ViewModels.Track;

public class TrackViewModelDisplayTests
{
    private readonly AppOptions _options = new() { TitleCasing = ETitleCasing.SentenceCase };
    private readonly IMessenger _messenger = new Messenger();
    private readonly TitleCasingService _casing;

    public TrackViewModelDisplayTests()
    {
        _casing = new TitleCasingService(_options, Mock.Of<IUiLanguageProvider>(), _messenger);
    }

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private TrackViewModel BuildViewModel(TrackDto track)
    {
        TrackViewModel sut = new(
            Mock.Of<IBackdropLoader>(),
            Mock.Of<IPlaylistMenuService>(),
            Placeholder<ResourceLoader>(),
            Mock.Of<IDialogService>(),
            Mock.Of<IPlayerService>(),
            Placeholder<TrackDetailDataLoader>(),
            Placeholder<TrackLyricsService>(),
            Placeholder<TrackScoreService>(),
            Placeholder<TrackEditService>(),
            Placeholder<TrackNavigationService>(),
            Mock.Of<IAppOptions>(),
            _casing,
            Mock.Of<ITrackScoreRegistry>(),
            NullLogger<TrackViewModel>.Instance);
        sut.SetData(track);

        return sut;
    }

    [Fact(DisplayName = "when_a_track_is_displayed_then_title_and_album_are_cased_and_the_raw_values_are_kept")]
    public void DisplayProperties_ApplyCasing_WithoutChangingTheDto()
    {
        // Arrange
        TrackDto track = new() { Id = 1, Title = "Too Dumb To Die", AlbumName = "The Long Road Home" };
        TrackViewModel sut = BuildViewModel(track);

        // Act
        string title = sut.DisplayTitle;
        string album = sut.DisplayAlbumName;

        // Assert
        Assert.Equal("Too dumb to die", title);
        Assert.Equal("The long road home", album);
        Assert.Equal("Too Dumb To Die", track.Title);
        Assert.Equal("The Long Road Home", track.AlbumName);
        Assert.Equal("Too Dumb To Die", sut.Title);
        Assert.Equal("The Long Road Home", sut.AlbumName);
    }

    [Fact(DisplayName = "when_the_mode_changes_without_any_message_then_the_next_read_uses_the_new_casing")]
    public void DisplayTitle_ModeChanged_NextReadUsesNewCasing()
    {
        // Arrange
        TrackViewModel sut = BuildViewModel(new TrackDto { Id = 1, Title = "too dumb to die" });
        _ = sut.DisplayTitle;
        _options.TitleCasing = ETitleCasing.TitleCase;
        _casing.Refresh();

        // Act
        string title = sut.DisplayTitle;

        // Assert
        Assert.Equal("Too Dumb to Die", title);
    }

    [Fact(DisplayName = "when_the_track_data_is_replaced_then_the_display_title_follows_the_new_title")]
    public void DisplayTitle_SetDataAgain_FollowsNewTitle()
    {
        // Arrange
        TrackViewModel sut = BuildViewModel(new TrackDto { Id = 1, Title = "first one here" });
        _ = sut.DisplayTitle;

        // Act
        sut.SetData(new TrackDto { Id = 2, Title = "SECOND One" });

        // Assert
        Assert.Equal("Second one", sut.DisplayTitle);
    }

    [Fact(DisplayName = "when_display_casing_is_refreshed_then_title_and_album_notify_a_change")]
    public void RefreshDisplayCasing_RaisesPropertyChanged()
    {
        // Arrange
        TrackViewModel sut = BuildViewModel(new TrackDto { Id = 1, Title = "a", AlbumName = "b" });
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        // Act
        sut.RefreshDisplayCasing();

        // Assert
        Assert.Contains(nameof(TrackViewModel.DisplayTitle), raised);
        Assert.Contains(nameof(TrackViewModel.DisplayAlbumName), raised);
    }

    [Fact(DisplayName = "when_the_mode_is_as_tagged_then_the_display_title_is_the_stored_value")]
    public void DisplayTitle_AsTagged_ReturnsStoredValue()
    {
        // Arrange
        _options.TitleCasing = ETitleCasing.AsTagged;
        TrackViewModel sut = BuildViewModel(new TrackDto { Id = 1, Title = "tOO dumb To DIE" });

        // Act
        string title = sut.DisplayTitle;

        // Assert
        Assert.Equal("tOO dumb To DIE", title);
    }
}