using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Rename;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Player;
using Rok.Services;
using Rok.ViewModels.Albums.Interfaces;
using Rok.ViewModels.Artist.Services;
using Rok.ViewModels.Common;
using Rok.ViewModels.Genre;
using Rok.ViewModels.Genre.Services;

namespace Rok.PresentationTests.ViewModels.Genre;

public class GenreViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlayerService> _player = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly Mock<IAlbumViewModelFactory> _albumFactory = new();
    private readonly Mock<IArtistPicture> _artistPicture = new();
    private readonly Mock<IBackdropLoader> _backdropLoader = new();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<IAppOptions> _appOptions = new();
    private readonly RecordingNavigationService _navigation = new();

    private sealed class RecordingNavigationService() : NavigationService(Mock.Of<ITelemetryClient>())
    {
        public List<long> NavigatedGenres { get; } = [];

        public override void NavigateToGenre(long genreId) => NavigatedGenres.Add(genreId);
    }

    private GenreViewModel BuildViewModel()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns(string.Empty);
        _appOptions.SetupGet(options => options.WriteTagsEnabled).Returns(true);

        GenreEditService editService = new(_mediator, _dialogService.Object, _appOptions.Object, _resources.Object, new Messenger(), Mock.Of<ITelemetryClient>(), NullLogger<GenreEditService>.Instance);

        return new GenreViewModel(
            _player.Object,
            _resources.Object,
            new GenreDataLoader(_mediator, _albumFactory.Object, NullLogger<GenreDataLoader>.Instance),
            new ArtistPictureService(_artistPicture.Object, NullLogger<ArtistPictureService>.Instance),
            _backdropLoader.Object,
            editService,
            _navigation,
            NullLogger<GenreViewModel>.Instance);
    }

    private void SetupGenreFound(long id)
    {
        _mediator.Setup<GetGenreByIdRequest, Result<GenreDto>>()
                 .Returns(Result<GenreDto>.Ok(new GenreDto { Id = id, Name = "Jazz" }));
        _mediator.Setup<GetAlbumsByGenreIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
    }

    [Fact(DisplayName = "when_the_genre_view_model_is_new_then_it_is_loading_and_commands_are_disabled")]
    public void NewViewModel_ShouldBeLoading_WithDisabledCommands()
    {
        // Arrange
        // Act
        GenreViewModel sut = BuildViewModel();

        // Assert
        Assert.Equal(DetailLoadState.Loading, sut.LoadState);
        Assert.False(sut.IsNotFound);
        Assert.False(sut.ListenCommand.CanExecute(null));
        Assert.False(sut.GenreFavoriteCommand.CanExecute(null));
    }

    [Fact(DisplayName = "when_the_genre_is_not_found_then_the_state_is_not_found_and_commands_stay_disabled")]
    public async Task LoadDataAsync_ShouldReportNotFound_WhenGenreIsMissing()
    {
        // Arrange
        _mediator.Setup<GetGenreByIdRequest, Result<GenreDto>>()
                 .Returns(Result<GenreDto>.Fail(NotFoundError.ForEntity("Genre", 7L)));
        GenreViewModel sut = BuildViewModel();

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal(DetailLoadState.NotFound, sut.LoadState);
        Assert.True(sut.IsNotFound);
        Assert.False(sut.ListenCommand.CanExecute(null));
        Assert.False(sut.GenreFavoriteCommand.CanExecute(null));
    }

    [Fact(DisplayName = "when_the_genre_loads_then_every_command_becomes_enabled")]
    public async Task LoadDataAsync_ShouldEnableCommands_WhenGenreIsFound()
    {
        // Arrange
        SetupGenreFound(7);
        GenreViewModel sut = BuildViewModel();

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal(DetailLoadState.Loaded, sut.LoadState);
        Assert.False(sut.IsNotFound);
        Assert.True(sut.ListenCommand.CanExecute(null));
        Assert.True(sut.GenreFavoriteCommand.CanExecute(null));
    }

    [Fact(DisplayName = "when_the_genre_is_not_loaded_then_the_empty_album_state_stays_hidden")]
    public async Task HasNoAlbums_ShouldBeFalse_UntilTheGenreIsLoaded()
    {
        // Arrange
        GenreViewModel sut = BuildViewModel();

        // Act
        bool whileLoading = sut.HasNoAlbums;

        _mediator.Setup<GetGenreByIdRequest, Result<GenreDto>>()
                 .Returns(Result<GenreDto>.Fail(NotFoundError.ForEntity("Genre", 7L)));
        await sut.LoadDataAsync(7);
        bool whenNotFound = sut.HasNoAlbums;

        // Assert
        Assert.False(whileLoading);
        Assert.False(whenNotFound);
    }

    [Fact(DisplayName = "when_the_genre_loads_then_every_command_raises_can_execute_changed")]
    public async Task LoadDataAsync_ShouldRaiseCanExecuteChanged_OnEveryCommand()
    {
        // Arrange
        SetupGenreFound(7);
        GenreViewModel sut = BuildViewModel();

        int listenRaised = 0;
        int favoriteRaised = 0;
        sut.ListenCommand.CanExecuteChanged += (_, _) => listenRaised++;
        sut.GenreFavoriteCommand.CanExecuteChanged += (_, _) => favoriteRaised++;

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        // The predicate alone is not enough: a command missing its NotifyCanExecuteChangedFor
        // attribute would still report CanExecute true, yet its button would stay greyed out.
        Assert.True(listenRaised > 0);
        Assert.True(favoriteRaised > 0);
    }

    [Fact(DisplayName = "when_the_genre_loads_with_no_album_then_the_empty_album_state_shows")]
    public async Task HasNoAlbums_ShouldBeTrue_WhenLoadedWithoutAlbum()
    {
        // Arrange
        SetupGenreFound(7);
        GenreViewModel sut = BuildViewModel();

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.True(sut.HasNoAlbums);
    }

    [Fact(DisplayName = "when_the_genre_loads_then_the_genre_and_its_computed_properties_are_notified")]
    public async Task LoadDataAsync_ShouldNotifyGenreAndComputedProperties()
    {
        // Arrange
        SetupGenreFound(7);
        GenreViewModel sut = BuildViewModel();
        List<string?> raised = [];
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Contains(nameof(sut.Genre), raised);
        Assert.Contains(nameof(sut.SubTitle), raised);
        Assert.Contains(nameof(sut.IsFavorite), raised);
    }

    [Fact(DisplayName = "when_the_genre_has_artists_albums_and_tracks_then_the_header_summary_joins_them")]
    public async Task HeaderSummary_ShouldJoinArtistsAlbumsAndTracks()
    {
        // Arrange
        _mediator.Setup<GetGenreByIdRequest, Result<GenreDto>>()
                 .Returns(Result<GenreDto>.Ok(new GenreDto { Id = 7, Name = "Jazz", ArtistCount = 14, AlbumCount = 1, TrackCount = 120 }));
        _mediator.Setup<GetAlbumsByGenreIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        GenreViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("genreSummaryArtists")).Returns("{0} artists");
        _resources.Setup(r => r.GetString("artistSummaryAlbum")).Returns("{0} album");
        _resources.Setup(r => r.GetString("listeningSummaryTracks")).Returns("{0} tracks");

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal("14 artists · 1 album · 120 tracks", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_genre_has_best_of_live_and_compilations_then_the_header_summary_lists_them")]
    public async Task HeaderSummary_ShouldListTheOtherAlbumKinds()
    {
        // Arrange
        _mediator.Setup<GetGenreByIdRequest, Result<GenreDto>>()
                 .Returns(Result<GenreDto>.Ok(new GenreDto { Id = 7, Name = "Jazz", AlbumCount = 1, BestofCount = 1, LiveCount = 2, CompilationCount = 3 }));
        _mediator.Setup<GetAlbumsByGenreIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        GenreViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("artistSummaryAlbum")).Returns("{0} album");
        _resources.Setup(r => r.GetString("artistSummaryBestOf")).Returns("{0} best of");
        _resources.Setup(r => r.GetString("artistSummaryLives")).Returns("{0} live albums");
        _resources.Setup(r => r.GetString("artistSummaryCompilations")).Returns("{0} compilations");

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal("1 album, 1 best of, 2 live albums, 3 compilations", sut.HeaderSummary);
    }

    [Fact(DisplayName = "when_the_genre_is_not_loaded_then_sorting_the_albums_is_disabled")]
    public void SortAlbumsCommand_ShouldBeDisabled_UntilTheGenreIsLoaded()
    {
        // Arrange
        GenreViewModel sut = BuildViewModel();

        // Act
        bool canSort = sut.SortAlbumsCommand.CanExecute("Name");

        // Assert
        Assert.False(canSort);
    }

    [Fact(DisplayName = "when_the_genre_is_a_favorite_then_the_favorite_label_offers_to_remove_it")]
    public async Task GenreFavoriteLabel_ShouldOfferToRemove_WhenTheGenreIsAFavorite()
    {
        // Arrange
        _mediator.Setup<GetGenreByIdRequest, Result<GenreDto>>()
                 .Returns(Result<GenreDto>.Ok(new GenreDto { Id = 7, Name = "Jazz", IsFavorite = true }));
        _mediator.Setup<GetAlbumsByGenreIdRequest, Result<IEnumerable<AlbumDto>>>()
                 .Returns(Result<IEnumerable<AlbumDto>>.Ok(new List<AlbumDto>()));
        GenreViewModel sut = BuildViewModel();
        _resources.Setup(r => r.GetString("listeningFavoriteAdd")).Returns("Add {0}");
        _resources.Setup(r => r.GetString("listeningFavoriteRemove")).Returns("Remove {0}");

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal("Remove Jazz", sut.GenreFavoriteLabel);
    }

    [Fact(DisplayName = "when_the_genre_loads_then_the_rename_merge_and_resume_commands_are_enabled")]
    public async Task LoadDataAsync_ShouldEnableTheEditCommands()
    {
        // Arrange
        SetupGenreFound(7);
        GenreViewModel sut = BuildViewModel();
        bool enabledBefore = sut.RenameGenreCommand.CanExecute(null) || sut.MergeGenreCommand.CanExecute(null) || sut.ResumeTagWriteCommand.CanExecute(null);

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.False(enabledBefore);
        Assert.True(sut.RenameGenreCommand.CanExecute(null));
        Assert.True(sut.MergeGenreCommand.CanExecute(null));
        Assert.True(sut.ResumeTagWriteCommand.CanExecute(null));
    }

    [Theory(DisplayName = "the_pending_write_bar_shows_only_when_a_write_is_pending_and_writing_tags_is_on")]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task ShowPendingTagWrite_FollowsThePendingStateAndTheOption(bool pending, bool writeTagsEnabled, bool expected)
    {
        // Arrange
        SetupGenreFound(7);
        _mediator.Setup<GetGenrePendingTagWriteRequest, Result<bool>>().Returns(Result<bool>.Ok(pending));
        GenreViewModel sut = BuildViewModel();
        _appOptions.SetupGet(options => options.WriteTagsEnabled).Returns(writeTagsEnabled);

        // Act
        await sut.LoadDataAsync(7);

        // Assert
        Assert.Equal(expected, sut.ShowPendingTagWrite);
    }

    [Fact(DisplayName = "a_merge_navigates_to_the_kept_genre")]
    public async Task MergeGenreCommand_Merged_NavigatesToTheKeptGenre()
    {
        // Arrange
        SetupGenreFound(7);
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([new GenreDto { Id = 9, Name = "Blues" }]);
        _mediator.Setup<GetGenreMergePreviewRequest, Result<GenreMergePreview>>()
                 .Returns(Result<GenreMergePreview>.Ok(new GenreMergePreview(7, "Jazz", 9, "Blues", 1, 1, 1, 1, 0, [])));
        _mediator.Setup<MergeGenresRequest, Result<GenreMergeOutcome>>()
                 .Returns(Result<GenreMergeOutcome>.Ok(new GenreMergeOutcome(new AlbumTagWriteOutcome(EArtistRenameState.Completed, 0, [], [], [], []), 9, [])));
        _dialogService.Setup(dialog => dialog.ShowMergeGenreAsync(It.IsAny<IReadOnlyList<GenreMergeChoice>>())).ReturnsAsync(new GenreMergeChoice(9, "Blues"));
        SetupWriteDialog();
        GenreViewModel sut = BuildViewModel();
        await sut.LoadDataAsync(7);

        // Act
        await sut.MergeGenreCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal([9L], _navigation.NavigatedGenres);
    }

    [Fact(DisplayName = "a_rename_reloads_the_displayed_genre_instead_of_navigating")]
    public async Task RenameGenreCommand_Renamed_ReloadsTheGenre()
    {
        // Arrange
        SetupGenreFound(7);
        _mediator.Setup<GetAllGenresRequest, IEnumerable<GenreDto>>().Returns([]);
        _mediator.Setup<GetGenreRenamePreviewRequest, Result<GenreRenamePreview>>()
                 .Returns(Result<GenreRenamePreview>.Ok(new GenreRenamePreview(7, "Jazz", "Nu Jazz", 1, 1, 1, [], null)));
        _mediator.Setup<RenameGenreRequest, Result<GenreRenameOutcome>>()
                 .Returns(Result<GenreRenameOutcome>.Ok(new GenreRenameOutcome(new AlbumTagWriteOutcome(EArtistRenameState.Completed, 0, [], [], [], []), [])));
        _dialogService
            .Setup(dialog => dialog.ShowRenameGenreAsync(It.IsAny<string>(), It.IsAny<Func<string, string?>>(), It.IsAny<Func<string, Task<string?>>>()))
            .Returns<string, Func<string, string?>, Func<string, Task<string?>>>(async (_, _, validate) =>
            {
                await validate("Nu Jazz");

                return "Nu Jazz";
            });
        SetupWriteDialog();
        GenreViewModel sut = BuildViewModel();
        await sut.LoadDataAsync(7);

        // Act
        await sut.RenameGenreCommand.ExecuteAsync(null);

        // Assert
        Assert.Empty(_navigation.NavigatedGenres);
        Assert.Equal(2, _mediator.Sent<GetGenreByIdRequest>().Count());
    }

    private void SetupWriteDialog()
    {
        _dialogService
            .Setup(dialog => dialog.ShowAlbumTagWriteAsync(It.IsAny<AlbumTagWritePrompt>(), It.IsAny<Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>()))
            .Returns<AlbumTagWritePrompt, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>>>(async (_, write) => (await write(new Progress<ArtistRenameProgress>())).Outcome);
    }
}