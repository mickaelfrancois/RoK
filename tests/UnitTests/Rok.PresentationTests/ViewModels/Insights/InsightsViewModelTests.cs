using Moq;
using Rok.Application.Features.Insights;
using Rok.Application.Features.Insights.Requests;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces;
using Rok.Services;
using Rok.Services.Diagnostics;
using Rok.ViewModels.Insights;

namespace Rok.PresentationTests.ViewModels.Insights;

public class InsightsViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IResourceService> _resources = new();
    private readonly Mock<NavigationService> _navigation = new(new Mock<ITelemetryClient>().Object, new NavigationTrail(TimeProvider.System), new CrashBreadcrumbs(TimeProvider.System));

    public InsightsViewModelTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _mediator.Setup<GetInsightsRequest, InsightsDto>().Returns(new InsightsDto());
    }

    private InsightsViewModel BuildSut() => new(_mediator, _resources.Object, _navigation.Object);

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

    [Fact(DisplayName = "recap_years_are_listed_from_the_most_recent_one")]
    public async Task LoadDataAsync_ListsRecapYearsInDescendingOrder()
    {
        // Arrange
        GivenYears(new RecapYearDto(2025, true), new RecapYearDto(2027, false), new RecapYearDto(2026, true));
        InsightsViewModel sut = BuildSut();

        // Act
        await sut.LoadDataAsync();

        // Assert
        Assert.True(sut.HasRecap);
        Assert.Equal([2027, 2026, 2025], sut.RecapYears);
        Assert.Equal(2027, sut.SelectedRecapYear);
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