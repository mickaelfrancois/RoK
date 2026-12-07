using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Messages;
using Rok.Services;
using Rok.Services.Diagnostics;
using Rok.Shared.Enums;
using Rok.ViewModels.Recap;

namespace Rok.PresentationTests.ViewModels.Recap;

public class YearRecapViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly IMessenger _messenger = new Messenger();
    private readonly Mock<IResourceService> _resources = new();
    private readonly Mock<IAlbumPictureService> _pictures = new();
    private readonly Mock<NavigationService> _navigation = new(new Mock<ITelemetryClient>().Object, new NavigationTrail(TimeProvider.System), new CrashBreadcrumbs(TimeProvider.System));
    private readonly List<PlaylistUpdatedMessage> _playlistMessages = [];

    public YearRecapViewModelTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _messenger.Subscribe<PlaylistUpdatedMessage>(m => _playlistMessages.Add(m));
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>().Returns([]);
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>()
            .Returns(Result<AlbumDto>.Fail(new NotFoundError("album.not_found", "not found")));
    }

    private YearRecapViewModel BuildSut()
        => new(_mediator, _messenger, _resources.Object, _pictures.Object, _navigation.Object, NullLogger<YearRecapViewModel>.Instance);

    private void GivenRecap(YearRecapDto recap)
        => _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>().Returns(Result<YearRecapDto>.Ok(recap));

    private static YearRecapDto FinalRecap() => new()
    {
        Year = 2026,
        IsFinal = true,
        Totals = new RecapTotalsDto { Listens = 120, Minutes = 4000, Tracks = 80, Artists = 30, Albums = 20, Genres = 6, ActiveDays = 90 },
        TopTracks = [new RecapRankedItemDto { Id = 1, Name = "Track", Subtitle = "Artist", AlbumId = 5, Listens = 12 }],
        TopTrackIds = [1, 2, 3]
    };

    [Fact(DisplayName = "loading_the_recap_never_creates_a_playlist")]
    public async Task LoadAsync_NeverSendsTheCreatePlaylistRequest()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.True(sut.HasData);
        Assert.Empty(_mediator.Sent<CreateYearTopPlaylistRequest>());
        Assert.Empty(_playlistMessages);
    }

    [Fact(DisplayName = "create_top_playlist_sends_one_request_and_a_playlist_message")]
    public async Task CreateTopPlaylist_Success_SendsOneRequestAndTheMessage()
    {
        // Arrange
        GivenRecap(FinalRecap());
        _mediator.Setup<CreateYearTopPlaylistRequest, Result<YearTopPlaylistResult>>().Returns(Result<YearTopPlaylistResult>.Ok(new YearTopPlaylistResult(42, false)));
        YearRecapViewModel sut = BuildSut();
        await sut.LoadAsync(2026);
        Assert.True(sut.CreateTopPlaylistCommand.CanExecute(null));

        // Act
        await sut.CreateTopPlaylistCommand.ExecuteAsync(null);

        // Assert
        CreateYearTopPlaylistRequest request = Assert.Single(_mediator.Sent<CreateYearTopPlaylistRequest>());
        Assert.Equal(2026, request.Year);
        PlaylistUpdatedMessage message = Assert.Single(_playlistMessages);
        Assert.Equal(42, message.Id);
        Assert.Equal(ActionType.Add, message.Action);
        Assert.True(sut.PlaylistExists);
        Assert.Equal("Recap_PlaylistCreated", sut.PlaylistStatus);
        Assert.True(sut.HasPlaylistStatus);
        Assert.Equal("Recap_UpdatePlaylistButton", sut.PlaylistButtonText);
        Assert.True(sut.CreateTopPlaylistCommand.CanExecute(null));
    }

    [Fact(DisplayName = "create_top_playlist_failure_sends_no_message_and_keeps_the_button_enabled")]
    public async Task CreateTopPlaylist_NothingLeft_SendsNoMessage()
    {
        // Arrange
        GivenRecap(FinalRecap());
        _mediator.Setup<CreateYearTopPlaylistRequest, Result<YearTopPlaylistResult>>()
            .Returns(Result<YearTopPlaylistResult>.Fail(new NotFoundError("recap.playlist_empty", "empty")));
        YearRecapViewModel sut = BuildSut();
        await sut.LoadAsync(2026);

        // Act
        await sut.CreateTopPlaylistCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(_playlistMessages);
        Assert.False(sut.PlaylistExists);
        Assert.True(sut.HasPlaylistStatus);
        Assert.True(sut.CreateTopPlaylistCommand.CanExecute(null));
    }

    [Fact(DisplayName = "button_offers_to_create_the_playlist_when_none_exists")]
    public async Task LoadAsync_NoPlaylist_OffersToCreate()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.False(sut.PlaylistExists);
        Assert.Equal("Recap_CreatePlaylistButton", sut.PlaylistButtonText);
    }

    [Fact(DisplayName = "button_offers_to_update_the_playlist_when_one_of_the_same_name_exists")]
    public async Task LoadAsync_PlaylistExists_OffersToUpdate()
    {
        // Arrange
        GivenRecap(FinalRecap());
        _resources.Setup(r => r.GetString("Recap_PlaylistName")).Returns("Top {0}");
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>()
            .Returns([new PlaylistHeaderDto { Id = 3, Name = " top 2026 " }]);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.True(sut.PlaylistExists);
        Assert.Equal("Recap_UpdatePlaylistButton", sut.PlaylistButtonText);
        Assert.Equal(PlaylistType.Classic, Assert.Single(_mediator.Sent<GetAllPlaylistsRequest>()).FilterType);
    }

    [Fact(DisplayName = "updating_the_playlist_sends_an_update_message_and_keeps_the_button_usable")]
    public async Task CreateTopPlaylist_Updated_SendsUpdateMessageAndStaysEnabled()
    {
        // Arrange
        GivenRecap(FinalRecap());
        _mediator.Setup<CreateYearTopPlaylistRequest, Result<YearTopPlaylistResult>>().Returns(Result<YearTopPlaylistResult>.Ok(new YearTopPlaylistResult(42, true)));
        YearRecapViewModel sut = BuildSut();
        await sut.LoadAsync(2026);

        // Act
        await sut.CreateTopPlaylistCommand.ExecuteAsync(null);

        // Assert
        PlaylistUpdatedMessage message = Assert.Single(_playlistMessages);
        Assert.Equal(ActionType.Update, message.Action);
        Assert.Equal("Recap_PlaylistUpdated", sut.PlaylistStatus);
        Assert.True(sut.CreateTopPlaylistCommand.CanExecute(null));
    }

    [Fact(DisplayName = "back_to_insights_navigates_to_the_insights_page")]
    public void OpenInsightsCommand_NavigatesToInsights()
    {
        // Arrange
        YearRecapViewModel sut = BuildSut();

        // Act
        sut.OpenInsightsCommand.Execute(null);

        // Assert
        _navigation.Verify(n => n.NavigateToInsights(), Times.Once);
    }

    [Fact(DisplayName = "top_albums_feature_the_first_and_list_the_next_four")]
    public async Task LoadAsync_TopAlbums_SplitsFeaturedAndOthers()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            TopAlbums = Enumerable.Range(1, 5).Select(i => new RecapRankedItemDto { Id = i, Name = $"Album {i}", Listens = 10 - i }).ToList()
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.True(sut.HasFeaturedAlbum);
        Assert.Equal("Album 1", sut.FeaturedAlbum!.Name);
        Assert.Equal([2, 3, 4, 5], sut.OtherTopAlbums.Select(a => a.Rank));
    }

    [Fact(DisplayName = "top_genres_carry_their_share_of_the_listening_time")]
    public async Task LoadAsync_TopGenres_ComputesPercentOfTheYear()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            Totals = new RecapTotalsDto { Listens = 120, Minutes = 200 },
            TopGenres = [new RecapRankedItemDto { Id = 1, Name = "Rock", Minutes = 50 }]
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        RecapGenreViewModel genre = Assert.Single(sut.TopGenres);
        Assert.Equal(25, genre.Percent);
        Assert.Equal(1, genre.Rank);
    }

    [Fact(DisplayName = "comparative_sections_are_hidden_without_a_previous_year")]
    public async Task LoadAsync_WithoutPreviousTotals_HidesTheComparativeSections()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.False(sut.ShowComparison);
        Assert.False(sut.ShowLoyalty);
        Assert.False(sut.ShowDiscoveries);
        Assert.All(sut.Totals, stat => Assert.Equal(string.Empty, stat.Diff));
    }

    [Fact(DisplayName = "comparative_sections_are_shown_with_a_previous_year")]
    public async Task LoadAsync_WithPreviousTotals_ShowsTheComparativeSections()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            Year = 2027,
            PreviousTotals = new RecapTotalsDto { Listens = 100, Minutes = 3000, Tracks = 70, Artists = 25, Albums = 18, Genres = 5, ActiveDays = 80 },
            Loyalty = new RecapLoyaltyDto(),
            Discoveries = new RecapDiscoveriesDto { NewArtists = [], NewAlbums = [] }
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2027);

        // Assert
        Assert.True(sut.ShowComparison);
        Assert.True(sut.ShowLoyalty);
        Assert.True(sut.HasNoReturningArtists);
        Assert.True(sut.ShowDiscoveries);
        Assert.Equal("+20", sut.Totals[1].Diff);
    }

    [Fact(DisplayName = "not_found_error_gives_the_empty_state")]
    public async Task LoadAsync_NotFound_SetsTheEmptyState()
    {
        // Arrange
        _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>()
            .Returns(Result<YearRecapDto>.Fail(new NotFoundError("recap.below_threshold", "below")));
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.True(sut.IsEmpty);
        Assert.False(sut.HasError);
        Assert.False(sut.HasData);
    }

    [Fact(DisplayName = "other_error_gives_the_error_state_not_an_exception")]
    public async Task LoadAsync_OtherError_SetsTheErrorState()
    {
        // Arrange
        _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>()
            .Returns(Result<YearRecapDto>.Fail(new OperationError("recap.failed", "failed")));
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.True(sut.IsEmpty);
        Assert.True(sut.HasError);
    }

    [Fact(DisplayName = "a_deleted_album_gives_no_cover_instead_of_an_exception")]
    public async Task LoadAsync_AlbumMissing_GivesNoCover()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        RecapRankItemViewModel track = Assert.Single(sut.TopTracks);
        Assert.Null(track.CoverPath);
        Assert.Equal("Track", track.Name);
    }

    [Fact(DisplayName = "an_existing_album_cover_is_exposed_as_a_file_path")]
    public async Task LoadAsync_AlbumWithPicture_ExposesTheCoverPath()
    {
        // Arrange
        GivenRecap(FinalRecap());
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>()
            .Returns(Result<AlbumDto>.Ok(new AlbumDto { Id = 5, AlbumPath = "C:\\Music\\Album" }));
        _pictures.Setup(p => p.PictureExists("C:\\Music\\Album")).Returns(true);
        _pictures.Setup(p => p.GetPictureFilePath("C:\\Music\\Album")).Returns("C:\\Music\\Album\\cover.jpg");
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal("C:\\Music\\Album\\cover.jpg", Assert.Single(sut.TopTracks).CoverPath);
    }

    [Fact(DisplayName = "calendar_has_seven_rows_of_53_weeks")]
    public async Task LoadAsync_BuildsTheCalendarGrid()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            CalendarDays = [new RecapCalendarDayDto { Date = new DateOnly(2026, 1, 1), Listens = 4, Minutes = 10 }]
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal(7, sut.CalendarRows.Count);
        Assert.All(sut.CalendarRows, row => Assert.Equal(53, row.Cells.Count));
        Assert.Equal(365, sut.CalendarRows.SelectMany(r => r.Cells).Count(c => c.IsInYear));
        Assert.Equal(1.0, sut.CalendarRows.SelectMany(r => r.Cells).Max(c => c.Intensity));
    }
}