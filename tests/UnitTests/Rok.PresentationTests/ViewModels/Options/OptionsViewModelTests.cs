using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Features.LibraryHealth;
using Rok.Application.Features.Statistics;
using Rok.Application.Features.Statistics.Requests;
using Rok.Application.Features.Tracks.Requests;
using Rok.Application.Interfaces;
using Rok.Services;
using Rok.ViewModels.LibraryHealth;
using Rok.ViewModels.Options;
using Rok.ViewModels.Statistics;

namespace Rok.PresentationTests.ViewModels.Options;

public class OptionsViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IOptionsPrompts> _prompts = new();
    private readonly OptionsNavigationState _state = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();

    public OptionsViewModelTests()
    {
        _mediator.Setup<GetStatisticsRequest, UserStatisticsDto>().Returns(new UserStatisticsDto());
        _mediator.Setup<GetLyricsStatisticsRequest, LyricsStatisticsDto>().Returns(new LyricsStatisticsDto());
        _mediator.Setup<ResetGenreListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResetArtistListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResetAlbumListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        _mediator.Setup<ResetTrackListenCountRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
    }

    private OptionsViewModel CreateSut() => new(
        _state,
        new StatisticsViewModel(_mediator),
        _prompts.Object,
        _telemetry.Object,
        NullLogger<OptionsViewModel>.Instance);

    private static LibraryHealthViewState HealthState() => new(
        ELibraryHealthSection.Quality,
        EIncompleteTagKind.MissingGenre,
        EArtistFilter.Names,
        EConsistencyFilter.Folders,
        null,
        12,
        "abba");

    [Fact(DisplayName = "opening_options_on_library_loads_no_statistics")]
    public async Task ActivateAsync_Library_LoadsNothing()
    {
        // Arrange
        OptionsViewModel sut = CreateSut();

        // Act
        EOptionsSection opened = sut.BeginVisit(false);
        EHealthActivation health = await sut.ActivateAsync(opened);

        // Assert
        Assert.Equal(EOptionsSection.Library, opened);
        Assert.Equal(EHealthActivation.None, health);
        Assert.Empty(_mediator.Sent<GetStatisticsRequest>());
    }

    [Fact(DisplayName = "first_statistics_activation_loads_once")]
    public async Task ActivateAsync_StatisticsTwice_LoadsOnce()
    {
        // Arrange
        OptionsViewModel sut = CreateSut();
        sut.BeginVisit(false);

        // Act
        await sut.ActivateAsync(EOptionsSection.Statistics);
        await sut.ActivateAsync(EOptionsSection.Library);
        await sut.ActivateAsync(EOptionsSection.Statistics);

        // Assert
        Assert.Single(_mediator.Sent<GetStatisticsRequest>());
        Assert.True(sut.Statistics.IsLoaded);
    }

    [Fact(DisplayName = "first_health_activation_starts_analysis_once")]
    public async Task ActivateAsync_HealthTwice_StartsAnalysisOnce()
    {
        // Arrange
        OptionsViewModel sut = CreateSut();
        sut.BeginVisit(false);

        // Act
        EHealthActivation first = await sut.ActivateAsync(EOptionsSection.Health);
        EHealthActivation second = await sut.ActivateAsync(EOptionsSection.Health);

        // Assert
        Assert.Equal(EHealthActivation.StartHealthAnalysis, first);
        Assert.Equal(EHealthActivation.None, second);
    }

    [Fact(DisplayName = "back_navigation_restores_section_and_health_state")]
    public async Task BeginVisit_BackOnHealth_RestoresHealth()
    {
        // Arrange
        LibraryHealthViewState saved = HealthState();
        _state.Section = EOptionsSection.Health;
        _state.Health = saved;
        OptionsViewModel sut = CreateSut();

        // Act
        EOptionsSection opened = sut.BeginVisit(true);
        EHealthActivation health = await sut.ActivateAsync(opened);

        // Assert
        Assert.Equal(EOptionsSection.Health, opened);
        Assert.Equal(EHealthActivation.RestoreHealth, health);
        Assert.Same(saved, sut.HealthStateToRestore);
    }

    [Fact(DisplayName = "back_navigation_to_library_loads_nothing")]
    public async Task BeginVisit_BackOnLibrary_LoadsNothing()
    {
        // Arrange
        _state.Section = EOptionsSection.Library;
        _state.Health = HealthState();
        OptionsViewModel sut = CreateSut();

        // Act
        EOptionsSection opened = sut.BeginVisit(true);
        EHealthActivation health = await sut.ActivateAsync(opened);

        // Assert
        Assert.Equal(EOptionsSection.Library, opened);
        Assert.Equal(EHealthActivation.None, health);
        Assert.Empty(_mediator.Sent<GetStatisticsRequest>());
    }

    [Fact(DisplayName = "forward_navigation_always_opens_the_library")]
    public void BeginVisit_Forward_OpensLibraryWhateverWasRemembered()
    {
        // Arrange
        _state.Section = EOptionsSection.About;
        OptionsViewModel sut = CreateSut();

        // Act
        EOptionsSection opened = sut.BeginVisit(false);

        // Assert
        Assert.Equal(EOptionsSection.Library, opened);
    }

    [Fact(DisplayName = "end_visit_keeps_section_and_health_state_only_when_health_was_opened")]
    public async Task EndVisit_KeepsSectionAndHealthState()
    {
        // Arrange
        LibraryHealthViewState previous = HealthState();
        _state.Health = previous;
        OptionsViewModel sut = CreateSut();
        sut.BeginVisit(false);
        await sut.ActivateAsync(EOptionsSection.About);

        // Act
        sut.EndVisit(null);

        // Assert
        Assert.Equal(EOptionsSection.About, _state.Section);
        Assert.Same(previous, _state.Health);
    }

    [Fact(DisplayName = "end_visit_saves_health_state_when_health_was_opened")]
    public async Task EndVisit_HealthOpened_SavesHealthState()
    {
        // Arrange
        _state.Health = HealthState();
        LibraryHealthViewState captured = HealthState() with { SearchText = "queen" };
        OptionsViewModel sut = CreateSut();
        sut.BeginVisit(false);
        await sut.ActivateAsync(EOptionsSection.Health);

        // Act
        sut.EndVisit(captured);

        // Assert
        Assert.Equal(EOptionsSection.Health, _state.Section);
        Assert.Same(captured, _state.Health);
    }

    [Fact(DisplayName = "reset_listen_counts_cancelled_sends_nothing")]
    public async Task ResetListenCountsAsync_Cancelled_SendsNothing()
    {
        // Arrange
        _prompts.Setup(p => p.ConfirmResetListenCountsAsync()).ReturnsAsync(false);
        OptionsViewModel sut = CreateSut();

        // Act
        await sut.ResetListenCountsAsync();

        // Assert
        Assert.Empty(_mediator.Sent<ResetGenreListenCountRequest>());
        Assert.Empty(_mediator.Sent<ResetArtistListenCountRequest>());
        Assert.Empty(_mediator.Sent<ResetAlbumListenCountRequest>());
        Assert.Empty(_mediator.Sent<ResetTrackListenCountRequest>());
    }

    [Fact(DisplayName = "reset_listen_counts_confirmed_sends_four_resets")]
    public async Task ResetListenCountsAsync_Confirmed_SendsFourResets()
    {
        // Arrange
        _prompts.Setup(p => p.ConfirmResetListenCountsAsync()).ReturnsAsync(true);
        OptionsViewModel sut = CreateSut();

        // Act
        await sut.ResetListenCountsAsync();

        // Assert
        Assert.Single(_mediator.Sent<ResetGenreListenCountRequest>());
        Assert.Single(_mediator.Sent<ResetArtistListenCountRequest>());
        Assert.Single(_mediator.Sent<ResetAlbumListenCountRequest>());
        Assert.Single(_mediator.Sent<ResetTrackListenCountRequest>());
    }

    [Fact(DisplayName = "reset_listen_counts_does_not_load_statistics_when_not_loaded")]
    public async Task ResetListenCountsAsync_StatisticsNotLoaded_DoesNotLoadThem()
    {
        // Arrange
        _prompts.Setup(p => p.ConfirmResetListenCountsAsync()).ReturnsAsync(true);
        OptionsViewModel sut = CreateSut();

        // Act
        await sut.ResetListenCountsAsync();

        // Assert
        Assert.False(sut.Statistics.IsLoaded);
        Assert.Empty(_mediator.Sent<GetStatisticsRequest>());
    }

    [Fact(DisplayName = "reset_listen_counts_reloads_statistics_when_loaded")]
    public async Task ResetListenCountsAsync_StatisticsLoaded_ReloadsThem()
    {
        // Arrange
        _prompts.Setup(p => p.ConfirmResetListenCountsAsync()).ReturnsAsync(true);
        OptionsViewModel sut = CreateSut();
        sut.BeginVisit(false);
        await sut.ActivateAsync(EOptionsSection.Statistics);

        // Act
        await sut.ResetListenCountsAsync();

        // Assert
        Assert.Equal(2, _mediator.Sent<GetStatisticsRequest>().Count());
    }

    [Fact(DisplayName = "opening_options_reports_the_options_screen")]
    public void BeginVisit_NewVisit_ReportsScreen()
    {
        // Arrange
        OptionsViewModel sut = CreateSut();

        // Act
        sut.BeginVisit(false);

        // Assert
        _telemetry.Verify(t => t.CaptureScreenAsync("OptionsPage"), Times.Once);
    }

    [Fact(DisplayName = "coming_back_to_options_reports_no_screen")]
    public void BeginVisit_BackNavigation_ReportsNoScreen()
    {
        // Arrange
        OptionsViewModel sut = CreateSut();

        // Act
        sut.BeginVisit(true);

        // Assert
        _telemetry.Verify(t => t.CaptureScreenAsync(It.IsAny<string>()), Times.Never);
    }
}