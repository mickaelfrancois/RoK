using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;

namespace Rok.ApplicationTests.Features.Recap;

public class GetRecapYearsRequestHandlerTests : RecapRequestHandlerTestBase
{
    private Task<Result<IReadOnlyList<RecapYearDto>>> HandleAsync(DateTimeOffset now)
        => new GetRecapYearsRequestHandler(Recaps.Object, CreateComposer(now)).Handle(new GetRecapYearsRequest(), CancellationToken.None);

    [Fact(DisplayName = "frozen_year_and_december_preview_are_listed_newest_first")]
    public async Task Handle_SnapshotAndPreview_ListsPreviewThenFinal()
    {
        // Arrange
        SetupFrozen(2026);
        SetupListens(500);

        // Act
        Result<IReadOnlyList<RecapYearDto>> result = await HandleAsync(December2027);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal([new RecapYearDto(2027, false), new RecapYearDto(2026, true)], result.Value);
    }

    [Fact(DisplayName = "years_before_the_first_recap_year_are_never_listed")]
    public async Task Handle_FrozenRowBeforeFirstYear_IsIgnored()
    {
        // Arrange
        SetupFrozen(2025, 2026);
        SetupListens(0);

        // Act
        Result<IReadOnlyList<RecapYearDto>> result = await HandleAsync(March2028);

        // Assert
        Assert.Equal([new RecapYearDto(2026, true)], result.Value);
    }

    [Fact(DisplayName = "preview_below_the_threshold_is_not_listed")]
    public async Task Handle_PreviewBelowThreshold_IsNotListed()
    {
        // Arrange
        SetupFrozen(2026);
        SetupListens(RecapCalendar.MinimumListens - 1);

        // Act
        Result<IReadOnlyList<RecapYearDto>> result = await HandleAsync(December2027);

        // Assert
        Assert.Equal([new RecapYearDto(2026, true)], result.Value);
    }

    [Fact(DisplayName = "listing_the_years_never_runs_the_full_computation")]
    public async Task Handle_Always_OnlyCountsListens()
    {
        // Arrange
        SetupFrozen(2026);
        SetupListens(500);
        SetupSource();

        // Act
        await HandleAsync(December2027);

        // Assert
        ListeningEvents.Verify(r => r.CountListensAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Once);
        ListeningEvents.Verify(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
        Recaps.Verify(r => r.GetAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}