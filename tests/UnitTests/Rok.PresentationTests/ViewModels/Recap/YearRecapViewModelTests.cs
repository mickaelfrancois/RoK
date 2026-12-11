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
        _titleCasing.Setup(t => t.Apply(It.IsAny<string?>())).Returns<string?>(v => (v ?? string.Empty).ToUpperInvariant());
        _messenger.Subscribe<PlaylistUpdatedMessage>(m => _playlistMessages.Add(m));
        _mediator.Setup<GetAllPlaylistsRequest, IEnumerable<PlaylistHeaderDto>>().Returns([]);
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>()
            .Returns(Result<AlbumDto>.Fail(new NotFoundError("album.not_found", "not found")));
    }

    private readonly Mock<ITitleCasingService> _titleCasing = new();

    private YearRecapViewModel BuildSut()
        => new(_mediator, _messenger, _resources.Object, _pictures.Object, _navigation.Object, _titleCasing.Object, NullLogger<YearRecapViewModel>.Instance);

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

    [Fact(DisplayName = "loading_a_recap_announces_its_year_and_status")]
    public async Task LoadAsync_Success_SendsTheViewedMessage()
    {
        // Arrange
        List<YearRecapViewedMessage> viewed = [];
        using IDisposable subscription = _messenger.Subscribe<YearRecapViewedMessage>(viewed.Add);
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        YearRecapViewedMessage message = Assert.Single(viewed);
        Assert.Equal(new YearRecapViewedMessage(2026, true), message);
    }

    [Fact(DisplayName = "a_missing_recap_is_not_announced_as_viewed")]
    public async Task LoadAsync_NotFound_SendsNoViewedMessage()
    {
        // Arrange
        List<YearRecapViewedMessage> viewed = [];
        using IDisposable subscription = _messenger.Subscribe<YearRecapViewedMessage>(viewed.Add);
        _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>()
            .Returns(Result<YearRecapDto>.Fail(new NotFoundError("recap.not_found", "not found")));
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Empty(viewed);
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
        Assert.Equal("ALBUM 1", sut.FeaturedAlbum!.Name);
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

    [Fact(DisplayName = "discoveries_list_at_most_five_new_artists_and_five_new_albums")]
    public async Task LoadAsync_ManyNewItems_ListsFiveOfEach()
    {
        // Arrange
        List<RecapRankedItemDto> items = Enumerable.Range(1, 10).Select(i => new RecapRankedItemDto { Id = i, Name = $"Item {i}", Listens = 20 - i }).ToList();
        GivenRecap(FinalRecap() with { Discoveries = new RecapDiscoveriesDto { NewArtists = items, NewArtistCount = 10, NewAlbums = items, NewAlbumCount = 10 } });
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal(["Item 1", "Item 2", "Item 3", "Item 4", "Item 5"], sut.NewArtists.Select(f => f.Label));
        Assert.Equal(5, sut.NewAlbums.Count);
    }

    [Fact(DisplayName = "library_additions_list_tracks_albums_artists_genres_and_playlists")]
    public async Task LoadAsync_AllAdditionCounts_ListsFiveFacts()
    {
        // Arrange
        GivenRecap(FinalRecap() with { Discoveries = new RecapDiscoveriesDto { AddedTracks = 40, AddedAlbums = 4, AddedArtists = 3, AddedGenres = 2, CreatedPlaylists = 1 } });
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal(["Recap_AddedTracks", "Recap_AddedAlbums", "Recap_AddedArtists", "Recap_AddedGenres", "Recap_CreatedPlaylists"], sut.LibraryAdditions.Select(f => f.Label));
        Assert.Equal(["40", "4", "3", "2", "1"], sut.LibraryAdditions.Select(f => f.Value));
    }

    [Fact(DisplayName = "a_recap_frozen_without_the_new_counts_lists_only_tracks_and_albums")]
    public async Task LoadAsync_UnknownAdditionCounts_ListsTracksAndAlbumsOnly()
    {
        // Arrange
        GivenRecap(FinalRecap() with { Discoveries = new RecapDiscoveriesDto { AddedTracks = 40, AddedAlbums = 4 } });
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal(["Recap_AddedTracks", "Recap_AddedAlbums"], sut.LibraryAdditions.Select(f => f.Label));
    }

    [Fact(DisplayName = "every_total_card_has_its_own_icon")]
    public async Task LoadAsync_Totals_EachHasADistinctGlyph()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.All(sut.Totals, stat => Assert.False(string.IsNullOrEmpty(stat.Glyph)));
        Assert.Equal(sut.Totals.Count, sut.Totals.Select(stat => stat.Glyph).Distinct().Count());
    }

    private static YearRecapDto RecapWithLinks() => FinalRecap() with
    {
        TopArtists = [new RecapRankedItemDto { Id = 11, Name = "Top artist", Listens = 9 }],
        TopAlbums = [new RecapRankedItemDto { Id = 21, Name = "Top album", AlbumId = 21, Listens = 8 }, new RecapRankedItemDto { Id = 22, Name = "Second album", AlbumId = 22, Listens = 7 }],
        Months = [new RecapMonthDto { Month = 1, Listens = 3, TopArtist = new RecapRankedItemDto { Id = 12, Name = "January artist", Listens = 3 } }, new RecapMonthDto { Month = 2 }],
        ArtistRace = [new RecapArtistRaceDto { ArtistId = 13, Name = "Racer", MonthlyListens = [1, 2] }],
        Discoveries = new RecapDiscoveriesDto
        {
            NewArtists = [new RecapRankedItemDto { Id = 14, Name = "New artist", Listens = 2 }],
            NewAlbums = [new RecapRankedItemDto { Id = 23, Name = "New album", Listens = 2 }]
        },
        Loyalty = new RecapLoyaltyDto
        {
            Faithful = [new RecapLoyalArtistDto { ArtistId = 15, Name = "Faithful", ConsecutiveYears = 3 }],
            Returning = [new RecapLoyalArtistDto { ArtistId = 16, Name = "Returning", LastSeenYear = 2020 }]
        }
    };

    [Fact(DisplayName = "every_artist_of_the_recap_opens_its_page")]
    public async Task LoadAsync_ArtistLinks_OpenTheArtistPage()
    {
        // Arrange
        GivenRecap(RecapWithLinks());
        YearRecapViewModel sut = BuildSut();
        await sut.LoadAsync(2026);

        // Act
        sut.TopArtists[0].OpenCommand!.Execute(null);
        sut.Months[0].OpenTopArtistCommand!.Execute(null);
        sut.ArtistRace[0].OpenCommand!.Execute(null);
        sut.NewArtists[0].OpenCommand!.Execute(null);
        sut.FaithfulArtists[0].OpenCommand!.Execute(null);
        sut.ReturningArtists[0].OpenCommand!.Execute(null);

        // Assert
        foreach (long artistId in new long[] { 11, 12, 13, 14, 15, 16 })
        {
            _navigation.Verify(n => n.NavigateToArtist(artistId), Times.Once);
        }
    }

    [Fact(DisplayName = "every_album_of_the_recap_opens_its_page")]
    public async Task LoadAsync_AlbumLinks_OpenTheAlbumPage()
    {
        // Arrange
        GivenRecap(RecapWithLinks());
        YearRecapViewModel sut = BuildSut();
        await sut.LoadAsync(2026);

        // Act
        sut.FeaturedAlbum!.OpenCommand!.Execute(null);
        sut.OtherTopAlbums[0].OpenCommand!.Execute(null);
        sut.NewAlbums[0].OpenCommand!.Execute(null);

        // Assert
        foreach (long albumId in new long[] { 21, 22, 23 })
        {
            _navigation.Verify(n => n.NavigateToAlbum(albumId), Times.Once);
        }
    }

    [Fact(DisplayName = "tracks_and_quiet_months_have_no_link")]
    public async Task LoadAsync_TracksAndQuietMonths_HaveNoLink()
    {
        // Arrange
        GivenRecap(RecapWithLinks());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Null(sut.TopTracks[0].OpenCommand);
        Assert.Null(sut.Months[1].OpenTopArtistCommand);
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
        Assert.Equal("TRACK", track.Name);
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

    [Fact(DisplayName = "calendar_keeps_out_of_year_cells_in_place_so_weekdays_stay_aligned")]
    public async Task LoadAsync_CalendarOutOfYearCellsAreTransparentPlaceholders()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        RecapCalendarCellViewModel mondayOfFirstWeek = sut.CalendarRows[0].Cells[0];
        RecapCalendarCellViewModel thursdayJanuaryFirst = sut.CalendarRows[3].Cells[0];
        Assert.False(mondayOfFirstWeek.IsInYear);
        Assert.Equal(0, mondayOfFirstWeek.CellOpacity);
        Assert.Null(mondayOfFirstWeek.Tooltip);
        Assert.True(thursdayJanuaryFirst.IsInYear);
        Assert.Equal(1, thursdayJanuaryFirst.CellOpacity);
    }

    [Fact(DisplayName = "calendar_of_a_leap_year_starting_on_sunday_has_54_weeks_and_keeps_december_31")]
    public async Task LoadAsync_LeapYearStartingSunday_Has54Weeks()
    {
        // Arrange
        GivenRecap(FinalRecap() with { Year = 2040 });
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2040);

        // Assert
        Assert.All(sut.CalendarRows, row => Assert.Equal(54, row.Cells.Count));
        Assert.Equal(366, sut.CalendarRows.SelectMany(r => r.Cells).Count(c => c.IsInYear));
        Assert.True(sut.CalendarRows[0].Cells[53].IsInYear);
    }

    [Fact(DisplayName = "calendar_month_labels_start_on_the_week_of_the_first_of_each_month")]
    public async Task LoadAsync_CalendarMonthLabelsSpanTheirWeeks()
    {
        // Arrange
        GivenRecap(FinalRecap());
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal(12, sut.CalendarMonthLabels.Count);
        Assert.Equal(4 * 16, sut.CalendarMonthLabels[0].Width);
        Assert.Equal(53 * 16, sut.CalendarMonthLabels.Sum(l => l.Width));
    }

    [Fact(DisplayName = "top_artists_by_month_shows_the_listens_of_each_month_and_the_year_total")]
    public async Task LoadAsync_ArtistRaceShowsMonthlyListensAndTotal()
    {
        // Arrange
        _resources.Setup(r => r.GetString("Recap_ListensFormat")).Returns("{0} listens");
        YearRecapDto recap = FinalRecap() with
        {
            ArtistRace =
            [
                new RecapArtistRaceDto { ArtistId = 1, Name = "Rammstein", MonthlyListens = [10, 0, 5, 0, 0, 0, 0, 0, 0, 0, 0, 20] }
            ]
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        RecapRaceRowViewModel row = Assert.Single(sut.ArtistRace);
        Assert.Equal("Rammstein", row.Name);
        Assert.Equal("35 listens", row.TotalText);
        Assert.Equal(12, row.Cells.Count);
        Assert.Equal("10", row.Cells[0].Text);
        Assert.Equal("·", row.Cells[1].Text);
        Assert.Equal(0, row.Cells[1].Intensity);
        Assert.Equal(1.0, row.Cells[11].Intensity);
        Assert.Equal(0.5, row.Cells[0].Intensity);
    }

    [Fact(DisplayName = "month_card_names_the_artist_of_the_month_with_its_listens")]
    public async Task LoadAsync_MonthCardLabelsTheArtistOfTheMonth()
    {
        // Arrange
        _resources.Setup(r => r.GetString("Recap_MonthTopArtistFormat")).Returns("Artist of the month: {0} · {1} listens");
        YearRecapDto recap = FinalRecap() with
        {
            Months =
            [
                new RecapMonthDto { Month = 1, Listens = 300, Minutes = 900, TopArtist = new RecapRankedItemDto { Id = 7, Name = "Snoop Dogg", Listens = 25 } },
                new RecapMonthDto { Month = 2, Listens = 0, Minutes = 0 }
            ]
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal("Artist of the month: Snoop Dogg · 25 listens", sut.Months[0].TopArtist);
        Assert.Equal(string.Empty, sut.Months[1].TopArtist);
    }

    [Fact(DisplayName = "recap_tracks_and_albums_are_cased_while_artists_and_subtitles_stay_raw")]
    public async Task LoadAsync_RankedItems_CasesTracksAndAlbumsOnly()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            TopTracks = [new RecapRankedItemDto { Id = 1, Name = "my track", Subtitle = "an artist", AlbumId = 5, Listens = 12 }],
            TopAlbums = [new RecapRankedItemDto { Id = 2, Name = "my album", Subtitle = "an artist", Listens = 8 }],
            TopArtists = [new RecapRankedItemDto { Id = 3, Name = "some artist", Listens = 20 }]
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal("MY TRACK", sut.TopTracks[0].Name);
        Assert.Equal("1. MY TRACK", sut.TopTracks[0].RankedName);
        Assert.Equal("an artist", sut.TopTracks[0].Subtitle);
        Assert.Equal("MY ALBUM", sut.TopAlbums[0].Name);
        Assert.Equal("MY ALBUM", sut.FeaturedAlbum!.Name);
        Assert.Equal("an artist", sut.TopAlbums[0].Subtitle);
        Assert.Equal("some artist", sut.TopArtists[0].Name);
    }

    [Fact(DisplayName = "recap_new_albums_are_cased_while_new_artists_stay_raw")]
    public async Task LoadAsync_NewItems_CasesAlbumsOnly()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            Discoveries = new RecapDiscoveriesDto
            {
                NewArtists = [new RecapRankedItemDto { Id = 1, Name = "new artist", Listens = 2 }],
                NewAlbums = [new RecapRankedItemDto { Id = 2, Name = "new album", Listens = 2 }]
            }
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        Assert.Equal("new artist", sut.NewArtists[0].Label);
        Assert.Equal("NEW ALBUM", sut.NewAlbums[0].Label);
    }

    [Fact(DisplayName = "recap_moment_title_is_cased_but_artist_stays_raw")]
    public async Task LoadAsync_Moment_CasesTheTitleOnly()
    {
        // Arrange
        YearRecapDto recap = FinalRecap() with
        {
            Rhythms = new RecapRhythmsDto
            {
                PeakHour = -1,
                FirstListen = new RecapMomentDto { TrackId = 1, Title = "first song", ArtistName = "the artist", PlayedAtLocal = new DateTime(2026, 1, 2) }
            }
        };
        GivenRecap(recap);
        YearRecapViewModel sut = BuildSut();

        // Act
        await sut.LoadAsync(2026);

        // Assert
        RecapFactViewModel fact = Assert.Single(sut.Rhythms, f => f.Label == "Recap_RhythmFirstListen");
        Assert.StartsWith("FIRST SONG · the artist · ", fact.Value);
    }
}