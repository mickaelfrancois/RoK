using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;

namespace Rok.ApplicationTests.Features.Recap;

public class FreezeYearRecapsRequestHandlerTests : RecapRequestHandlerTestBase
{
    private readonly List<int> _frozen = [];

    private FreezeYearRecapsRequestHandler CreateHandler(DateTimeOffset now)
    {
        Recaps.Setup(r => r.GetFrozenYearsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => _frozen.ToList());
        Recaps.Setup(r => r.GetAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync((int year, CancellationToken _) => new YearRecapDto { Year = year, IsFinal = true });
        Recaps.Setup(r => r.TryInsertAsync(It.IsAny<YearRecapDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((YearRecapDto recap, CancellationToken _) =>
            {
                if (_frozen.Contains(recap.Year)) return false;

                _frozen.Add(recap.Year);
                return true;
            });

        return new FreezeYearRecapsRequestHandler(Recaps.Object, CreateComposer(now));
    }

    [Fact(DisplayName = "first_launch_in_2028_freezes_both_missing_years")]
    public async Task Handle_TwoMissingYears_FreezesBoth()
    {
        // Arrange
        SetupListens(500);
        SetupSource();
        FreezeYearRecapsRequestHandler handler = CreateHandler(March2028);

        // Act
        Result<int> result = await handler.Handle(new FreezeYearRecapsRequest(), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(2, result.Value);
        Assert.Equal([2026, 2027], _frozen);
    }

    [Fact(DisplayName = "freezing_twice_freezes_nothing_the_second_time")]
    public async Task Handle_SecondRun_FreezesNothing()
    {
        // Arrange
        SetupListens(500);
        SetupSource();
        FreezeYearRecapsRequestHandler handler = CreateHandler(March2028);
        await handler.Handle(new FreezeYearRecapsRequest(), CancellationToken.None);
        ListeningEvents.Invocations.Clear();

        // Act
        Result<int> result = await handler.Handle(new FreezeYearRecapsRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(0, result.Value);
        ListeningEvents.Verify(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact(DisplayName = "year_below_the_threshold_is_not_frozen_and_not_computed")]
    public async Task Handle_BelowThreshold_SkipsTheYear()
    {
        // Arrange
        SetupListens(RecapCalendar.MinimumListens - 1);
        SetupSource();
        FreezeYearRecapsRequestHandler handler = CreateHandler(March2028);

        // Act
        Result<int> result = await handler.Handle(new FreezeYearRecapsRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(0, result.Value);
        Assert.Empty(_frozen);
        ListeningEvents.Verify(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact(DisplayName = "an_unreadable_frozen_year_is_never_frozen_again")]
    public async Task Handle_UnreadableFrozenYear_IsLeftAlone()
    {
        // Arrange
        _frozen.Add(2026);
        SetupListens(500);
        SetupSource();
        FreezeYearRecapsRequestHandler handler = CreateHandler(March2028);
        Recaps.Setup(r => r.GetAsync(2026, It.IsAny<CancellationToken>())).ReturnsAsync((YearRecapDto?)null);

        // Act
        Result<int> result = await handler.Handle(new FreezeYearRecapsRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(1, result.Value);
        Assert.Equal([2026, 2027], _frozen);
    }
}