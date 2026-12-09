using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.Recap;

public abstract class RecapRequestHandlerTestBase
{
    protected static readonly DateTimeOffset March2028 = new(2028, 3, 10, 12, 0, 0, TimeSpan.Zero);
    protected static readonly DateTimeOffset December2027 = new(2027, 12, 10, 12, 0, 0, TimeSpan.Zero);

    protected readonly Mock<IListeningEventRepository> ListeningEvents = new();
    protected readonly Mock<IYearRecapRepository> Recaps = new();

    protected YearRecapComposer CreateComposer(DateTimeOffset now)
    {
        FakeTimeProvider time = new(now);
        time.SetLocalTimeZone(TimeZoneInfo.Utc);

        return new YearRecapComposer(ListeningEvents.Object, Recaps.Object, time);
    }

    protected void SetupListens(int count)
    {
        ListeningEvents.Setup(r => r.CountListensAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>())).ReturnsAsync(count);
    }

    protected void SetupSource()
    {
        ListeningEvents
            .Setup(r => r.GetYearRecapSourceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(new YearRecapSource([], new Dictionary<long, DateTime>(), new Dictionary<long, DateTime>(), 0, 0, 0, 0, 0, null, []));
    }

    protected void SetupFrozen(params int[] years)
    {
        Recaps.Setup(r => r.GetFrozenYearsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(years);
    }

    protected void SetupSnapshot(int year)
    {
        Recaps.Setup(r => r.GetAsync(year, It.IsAny<CancellationToken>())).ReturnsAsync(new YearRecapDto { Year = year, IsFinal = true });
    }
}