using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Rok.Application.Features.Recap;
using Rok.Application.Features.Recap.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Options;
using Rok.Services;
using Rok.Services.Diagnostics;
using Rok.ViewModels.Recap;

namespace Rok.PresentationTests.ViewModels.Recap;

public class RecapBannerViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly AppOptions _options = new();
    private readonly Mock<ISettingsFile> _settings = new();
    private readonly Mock<IResourceService> _resources = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Mock<NavigationService> _navigation = new(new Mock<ITelemetryClient>().Object, new NavigationTrail(TimeProvider.System), new CrashBreadcrumbs(TimeProvider.System));

    public RecapBannerViewModelTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _resources.Setup(r => r.GetString("Recap_BannerPreviewTitle")).Returns("preview {0}");
        _resources.Setup(r => r.GetString("Recap_BannerFinalTitle")).Returns("final {0}");
    }

    private RecapBannerViewModel BuildSut()
        => new(_mediator, _options, _settings.Object, _navigation.Object, _resources.Object, _time, NullLogger<RecapBannerViewModel>.Instance);

    private void GivenNow(int year, int month) => _time.SetUtcNow(new DateTimeOffset(year, month, 15, 12, 0, 0, TimeSpan.Zero));

    private void GivenYears(params RecapYearDto[] years)
        => _mediator.Setup<GetRecapYearsRequest, Result<IReadOnlyList<RecapYearDto>>>().Returns(Result<IReadOnlyList<RecapYearDto>>.Ok(years));

    [Fact(DisplayName = "banner_shows_the_preview_in_december")]
    public async Task RefreshAsync_ShowsThePreview_InDecember()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        RecapBannerViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.True(sut.IsVisible);
        Assert.Equal(2026, sut.Year);
        Assert.Equal("preview 2026", sut.Title);
    }

    [Fact(DisplayName = "banner_shows_the_final_recap_in_january")]
    public async Task RefreshAsync_ShowsTheFinalRecap_InJanuary()
    {
        // Arrange
        GivenNow(2027, 1);
        GivenYears(new RecapYearDto(2026, true));
        RecapBannerViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.True(sut.IsVisible);
        Assert.Equal(2026, sut.Year);
        Assert.Equal("final 2026", sut.Title);
    }

    [Theory(DisplayName = "banner_is_hidden_outside_december_and_january")]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(11)]
    public async Task RefreshAsync_Hides_OutsideTheWindow(int month)
    {
        // Arrange
        GivenNow(2026, month);
        GivenYears(new RecapYearDto(2026, false), new RecapYearDto(2025, true));
        RecapBannerViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.False(sut.IsVisible);
        Assert.Empty(_mediator.Sent<GetRecapYearsRequest>());
    }

    [Fact(DisplayName = "banner_is_hidden_when_the_year_has_no_recap")]
    public async Task RefreshAsync_Hides_WhenTheYearIsNotListed()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears();
        RecapBannerViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.False(sut.IsVisible);
    }

    [Fact(DisplayName = "closing_the_banner_hides_it_and_remembers_the_key")]
    public async Task CloseCommand_HidesTheBannerAndPersistsTheKey()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        RecapBannerViewModel sut = BuildSut();
        await sut.RefreshAsync();

        // Act
        await sut.CloseCommand.ExecuteAsync(null);

        // Assert
        Assert.False(sut.IsVisible);
        Assert.Equal("2026-preview", _options.RecapBannerDismissedKey);
        _settings.Verify(s => s.SaveAsync(_options), Times.Once);
    }

    [Fact(DisplayName = "closed_banner_stays_hidden_for_its_key_but_the_final_one_shows")]
    public async Task RefreshAsync_StaysHidden_ForTheClosedKeyOnly()
    {
        // Arrange
        _options.RecapBannerDismissedKey = "2026-preview";
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        RecapBannerViewModel sut = BuildSut();

        // Act
        await sut.RefreshAsync();
        bool previewVisible = sut.IsVisible;

        GivenNow(2027, 1);
        GivenYears(new RecapYearDto(2026, true));
        await sut.RefreshAsync();

        // Assert
        Assert.False(previewVisible);
        Assert.True(sut.IsVisible);
        Assert.Equal("final 2026", sut.Title);
    }

    [Fact(DisplayName = "opening_the_banner_navigates_to_its_year")]
    public async Task OpenCommand_NavigatesToTheBannerYear()
    {
        // Arrange
        GivenNow(2026, 12);
        GivenYears(new RecapYearDto(2026, false));
        RecapBannerViewModel sut = BuildSut();
        await sut.RefreshAsync();

        // Act
        sut.OpenCommand.Execute(null);

        // Assert
        _navigation.Verify(n => n.NavigateToYearRecap(2026), Times.Once);
    }
}