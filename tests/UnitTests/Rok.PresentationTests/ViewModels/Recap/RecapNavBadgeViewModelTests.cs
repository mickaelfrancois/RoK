using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Options;
using Rok.ViewModels.Recap;

namespace Rok.PresentationTests.ViewModels.Recap;

public class RecapNavBadgeViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly AppOptions _options = new();
    private readonly Mock<ISettingsFile> _settings = new();
    private readonly FakeTimeProvider _time = new();

    public RecapNavBadgeViewModelTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
    }

    private RecapNavBadgeViewModel BuildSut()
        => new(_mediator, _options, _settings.Object, _time, NullLogger<RecapNavBadgeViewModel>.Instance);

    private void GivenNow(int year, int month) => _time.SetUtcNow(new DateTimeOffset(year, month, 15, 12, 0, 0, TimeSpan.Zero));

    private void GivenYears(params RecapYearDto[] years)
        => _mediator.Setup<GetRecapYearsRequest, Result<IReadOnlyList<RecapYearDto>>>().Returns(Result<IReadOnlyList<RecapYearDto>>.Ok(years));

    [Fact(DisplayName = "badge_shows_when_the_december_preview_is_available")]
    public async Task RefreshAsync_Shows_WhenThePreviewIsAvailable()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        RecapNavBadgeViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.True(sut.IsVisible);
    }

    [Theory(DisplayName = "badge_is_hidden_outside_december_and_january")]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(11)]
    public async Task RefreshAsync_Hides_OutsideTheWindow(int month)
    {
        // Arrange
        GivenNow(2026, month);
        GivenYears(new RecapYearDto(2026, false), new RecapYearDto(2025, true));
        RecapNavBadgeViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.False(sut.IsVisible);
        Assert.Empty(_mediator.Sent<GetRecapYearsRequest>());
    }

    [Fact(DisplayName = "badge_is_hidden_when_the_highlighted_recap_is_not_available")]
    public async Task RefreshAsync_Hides_WhenTheRecapIsNotListed()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2025, true));
        RecapNavBadgeViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.False(sut.IsVisible);
    }

    [Fact(DisplayName = "opening_the_preview_hides_the_badge_and_remembers_it")]
    public async Task MarkSeenAsync_ForThePreview_HidesAndPersists()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        RecapNavBadgeViewModel sut = BuildSut();
        await sut.RefreshAsync();

        // Act
        await sut.MarkSeenAsync(2026, isFinal: false);
        await sut.RefreshAsync();

        // Assert
        Assert.False(sut.IsVisible);
        Assert.Equal("2026-preview", _options.RecapNavBadgeSeenKey);
        _settings.Verify(s => s.SaveAsync(_options), Times.Once);
    }

    [Fact(DisplayName = "seen_preview_lets_the_badge_come_back_for_the_final_recap")]
    public async Task RefreshAsync_ShowsTheFinalRecap_AfterTheSeenPreview()
    {
        // Arrange
        _options.RecapNavBadgeSeenKey = "2026-preview";
        GivenNow(2027, 1);
        GivenYears(new RecapYearDto(2026, true));
        RecapNavBadgeViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.True(sut.IsVisible);
    }

    [Fact(DisplayName = "opening_a_recap_after_the_window_closed_hides_a_stale_badge")]
    public async Task MarkSeenAsync_AfterTheWindow_HidesTheStaleBadge()
    {
        // Arrange
        GivenNow(2027, 1);
        GivenYears(new RecapYearDto(2026, true));
        RecapNavBadgeViewModel sut = BuildSut();
        await sut.RefreshAsync();
        GivenNow(2027, 2);

        // Act
        await sut.MarkSeenAsync(2026, isFinal: true);

        // Assert
        Assert.False(sut.IsVisible);
    }

    [Fact(DisplayName = "opening_another_recap_leaves_the_badge_on")]
    public async Task MarkSeenAsync_ForAnotherRecap_LeavesTheBadge()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false), new RecapYearDto(2025, true));
        RecapNavBadgeViewModel sut = BuildSut();
        await sut.RefreshAsync();

        // Act
        await sut.MarkSeenAsync(2025, isFinal: true);

        // Assert
        Assert.True(sut.IsVisible);
        Assert.Equal(string.Empty, _options.RecapNavBadgeSeenKey);
        _settings.Verify(s => s.SaveAsync(It.IsAny<IAppOptions>()), Times.Never);
    }
}