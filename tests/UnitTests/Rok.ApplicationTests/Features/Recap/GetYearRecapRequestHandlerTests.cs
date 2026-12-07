using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;

namespace Rok.ApplicationTests.Features.Recap;

public class GetYearRecapRequestHandlerTests : RecapRequestHandlerTestBase
{
    private Task<Result<YearRecapDto>> HandleAsync(int year, DateTimeOffset now)
        => new GetYearRecapRequestHandler(Recaps.Object, CreateComposer(now)).Handle(new GetYearRecapRequest(year), CancellationToken.None);

    [Fact(DisplayName = "year_below_the_listen_threshold_has_no_recap_and_nothing_is_written")]
    public async Task Handle_BelowThreshold_FailsWithoutInsert()
    {
        // Arrange
        SetupFrozen();
        SetupListens(RecapCalendar.MinimumListens - 1);
        SetupSource();

        // Act
        Result<YearRecapDto> result = await HandleAsync(2026, March2028);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("recap.below_threshold");
        Recaps.Verify(r => r.TryInsertAsync(It.IsAny<YearRecapDto>(), It.IsAny<CancellationToken>()), Times.Never);
        ListeningEvents.Verify(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact(DisplayName = "frozen_year_returns_the_snapshot_without_any_recompute")]
    public async Task Handle_FrozenYear_ReturnsSnapshotWithoutRecompute()
    {
        // Arrange
        SetupFrozen(2026);
        SetupSnapshot(2026);

        // Act
        Result<YearRecapDto> result = await HandleAsync(2026, March2028);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(2026, result.Value.Year);
        ListeningEvents.Verify(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
        ListeningEvents.Verify(r => r.CountListensAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact(DisplayName = "frozen_year_with_an_unreadable_payload_is_unavailable_and_never_recomputed")]
    public async Task Handle_UnreadableSnapshot_FailsWithoutRecomputeNorInsert()
    {
        // Arrange
        SetupFrozen(2026);
        Recaps.Setup(r => r.GetAsync(2026, It.IsAny<CancellationToken>())).ReturnsAsync((YearRecapDto?)null);
        SetupListens(500);
        SetupSource();

        // Act
        Result<YearRecapDto> result = await HandleAsync(2026, March2028);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("recap.unreadable");
        ListeningEvents.Verify(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
        Recaps.Verify(r => r.TryInsertAsync(It.IsAny<YearRecapDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "past_year_without_snapshot_is_computed_then_frozen_once")]
    public async Task Handle_PastYearNotFrozen_ComputesAndInsertsOnce()
    {
        // Arrange
        SetupFrozen();
        SetupListens(500);
        SetupSource();
        Recaps.Setup(r => r.TryInsertAsync(It.IsAny<YearRecapDto>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        Result<YearRecapDto> result = await HandleAsync(2026, March2028);

        // Assert
        result.Should().BeSuccess();
        Assert.True(result.Value.IsFinal);
        Recaps.Verify(r => r.TryInsertAsync(It.Is<YearRecapDto>(d => d.Year == 2026), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "december_preview_is_computed_on_the_fly_and_never_frozen")]
    public async Task Handle_CurrentYearInDecember_ComputesPreviewWithoutInsert()
    {
        // Arrange
        SetupFrozen();
        SetupListens(500);
        SetupSource();

        // Act
        Result<YearRecapDto> result = await HandleAsync(2027, December2027);

        // Assert
        result.Should().BeSuccess();
        Assert.False(result.Value.IsFinal);
        Recaps.Verify(r => r.TryInsertAsync(It.IsAny<YearRecapDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "running_year_outside_december_has_no_recap")]
    public async Task Handle_CurrentYearOutsideDecember_NotAvailable()
    {
        // Arrange
        SetupFrozen();
        SetupListens(500);
        SetupSource();

        // Act
        Result<YearRecapDto> result = await HandleAsync(2028, March2028);

        // Assert
        result.Should().BeFailure().And.HaveErrorWithCode("recap.not_available");
    }
}