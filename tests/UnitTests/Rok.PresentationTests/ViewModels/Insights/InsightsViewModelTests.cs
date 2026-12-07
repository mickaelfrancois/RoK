using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Requests;
using Rok.Application.Features.Insights;
using Rok.Application.Features.Insights.Requests;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Services;
using Rok.Services.Diagnostics;
using Rok.ViewModels.Insights;

namespace Rok.PresentationTests.ViewModels.Insights;

public class InsightsViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IResourceService> _resources = new();
    private readonly Mock<IAlbumPictureService> _pictures = new();
    private FakeTimeProvider _time = new();
    private readonly Mock<NavigationService> _navigation = new(new Mock<ITelemetryClient>().Object, new NavigationTrail(TimeProvider.System), new CrashBreadcrumbs(TimeProvider.System));

    public InsightsViewModelTests()
    {
        GivenNow(2027, 6);
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _mediator.Setup<GetAlbumByIdRequest, Result<AlbumDto>>().Returns(Result<AlbumDto>.Fail(new NotFoundError("album.not_found", "not found")));
        _mediator.Setup<GetInsightsRequest, InsightsDto>().Returns(new InsightsDto());
    }

    private InsightsViewModel BuildSut() => new(_mediator, _resources.Object, _navigation.Object, _time, _pictures.Object, NullLogger<InsightsViewModel>.Instance);

    private void GivenNow(int year, int month)
    {
        _time = new FakeTimeProvider(new DateTimeOffset(year, month, 15, 12, 0, 0, TimeSpan.Zero));
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
    }

    private void GivenRecap(int year, bool isFinal)
        => _mediator.Setup<GetYearRecapRequest, Result<YearRecapDto>>().Returns(Result<YearRecapDto>.Ok(new YearRecapDto
        {
            Year = year,
            IsFinal = isFinal,
            Totals = new RecapTotalsDto { Listens = 120, Artists = 30 },
            TopAlbums = [new RecapRankedItemDto { Id = 1, Name = "A", AlbumId = 5 }, new RecapRankedItemDto { Id = 2, Name = "B", AlbumId = 6 }]
        }));

    private void GivenYears(params RecapYearDto[] years)
        => _mediator.Setup<GetRecapYearsRequest, Result<IReadOnlyList<RecapYearDto>>>().Returns(Result<IReadOnlyList<RecapYearDto>>.Ok(years));

    [Fact(DisplayName = "recap_entry_is_hidden_when_no_year_is_available")]
    public async Task LoadDataAsync_HidesTheRecapEntry_WhenNoYear()
    {
        // Arrange
        GivenYears();
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.False(sut.HasRecap);
        Assert.Empty(sut.RecapYears);
        Assert.Null(sut.SelectedRecapYear);
    }

    [Fact(DisplayName = "recap_years_are_listed_from_the_most_recent_frozen_one")]
    public async Task LoadDataAsync_ListsRecapYearsInDescendingOrder()
    {
        // Arrange
        GivenYears(new RecapYearDto(2025, true), new RecapYearDto(2027, false), new RecapYearDto(2026, true));
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.True(sut.HasRecap);
        Assert.Equal([2026, 2025], sut.RecapYears);
        Assert.Equal(2026, sut.SelectedRecapYear);
    }

    [Fact(DisplayName = "no_panel_and_a_discreet_picker_outside_december_and_january")]
    public async Task LoadDataAsync_OutsideThePanelSeason_ShowsThePickerOnly()
    {
        // Arrange
        GivenNow(2027, 3);
        GivenYears(new RecapYearDto(2026, true));
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.False(sut.HasRecapPanel);
        Assert.True(sut.ShowRecapPicker);
        Assert.Empty(_mediator.Sent<GetYearRecapRequest>());
    }

    [Fact(DisplayName = "picker_is_hidden_until_a_year_is_frozen")]
    public async Task LoadDataAsync_NoFrozenYear_HidesThePicker()
    {
        // Arrange
        GivenNow(2027, 3);
        GivenYears();
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.False(sut.ShowRecapPicker);
    }

    [Fact(DisplayName = "december_shows_the_preview_panel_of_the_running_year")]
    public async Task LoadDataAsync_December_ShowsThePreviewPanel()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        GivenRecap(2026, false);
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.True(sut.HasRecapPanel);
        Assert.Equal(2026, sut.RecapPanelYear);
        Assert.Equal("INSIGHTS_RECAPPANELKICKERPREVIEW", sut.RecapPanelKicker);
        Assert.Equal("Insights_RecapPanelTitle", sut.RecapPanelTitle);
        Assert.Equal(2, sut.RecapPanelCovers.Count);
        Assert.False(sut.ShowRecapPicker);
        Assert.False(sut.HasRecap);
    }

    [Fact(DisplayName = "january_shows_the_final_panel_of_the_previous_year_and_offers_the_older_ones")]
    public async Task LoadDataAsync_January_ShowsTheFinalPanelOfThePreviousYear()
    {
        // Arrange
        GivenNow(2028, 1);
        GivenYears(new RecapYearDto(2027, true), new RecapYearDto(2026, true));
        GivenRecap(2027, true);
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.True(sut.HasRecapPanel);
        Assert.Equal(2027, sut.RecapPanelYear);
        Assert.Equal("INSIGHTS_RECAPPANELKICKERFINAL", sut.RecapPanelKicker);
        Assert.Equal([2026], sut.RecapYears);
        Assert.True(sut.HasRecap);
    }

    [Fact(DisplayName = "panel_is_hidden_when_the_recap_of_the_highlighted_year_is_not_available")]
    public async Task LoadDataAsync_DecemberWithoutPreview_HidesThePanel()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2025, true));
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.False(sut.HasRecapPanel);
        Assert.Empty(_mediator.Sent<GetYearRecapRequest>());
    }

    [Fact(DisplayName = "panel_stays_visible_when_the_month_has_no_data")]
    public async Task LoadDataAsync_DecemberWithEmptyMonth_KeepsThePanel()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        GivenRecap(2026, false);
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.False(sut.HasData);
        Assert.True(sut.HasRecapPanel);
    }

    [Fact(DisplayName = "opening_the_panel_navigates_to_the_panel_year")]
    public async Task OpenRecapPanelCommand_NavigatesToThePanelYear()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        GivenRecap(2026, false);
        InsightsViewModel sut = BuildSut();
        await sut.LoadDataAsync();

        // Act
        sut.OpenRecapPanelCommand.Execute(null);

        // Assert
        _navigation.Verify(n => n.NavigateToYearRecap(2026), Times.Once);
    }

    [Fact(DisplayName = "recap_entry_stays_available_when_the_current_month_has_no_data")]
    public async Task LoadDataAsync_KeepsTheRecapEntry_WhenTheMonthIsEmpty()
    {
        // Arrange
        GivenYears(new RecapYearDto(2026, true));
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.False(sut.HasData);
        Assert.True(sut.IsEmpty);
        Assert.True(sut.HasRecap);
        Assert.Equal([2026], sut.RecapYears);
    }

    [Fact(DisplayName = "opening_the_recap_navigates_to_the_selected_year")]
    public async Task OpenRecapCommand_NavigatesToTheSelectedYear()
    {
        // Arrange
        GivenYears(new RecapYearDto(2026, true), new RecapYearDto(2025, true));
        InsightsViewModel sut = BuildSut();
        await sut.LoadDataAsync();
        sut.SelectedRecapYear = 2025;

        // Act
        sut.OpenRecapCommand.Execute(null);

        // Assert
        _navigation.Verify(n => n.NavigateToYearRecap(2025), Times.Once);
    }
}