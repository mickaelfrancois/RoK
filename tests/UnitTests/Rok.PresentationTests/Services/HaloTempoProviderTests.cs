using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Entities;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class HaloTempoProviderTests
{
    private readonly Mock<ITrackAnalysisRepository> _repository = new();
    private readonly HaloTempoProvider _provider;

    public HaloTempoProviderTests()
    {
        _provider = new HaloTempoProvider(_repository.Object, NullLogger<HaloTempoProvider>.Instance);
    }

    [Fact(DisplayName = "stored_tempo_gives_one_beat_half_period")]
    public async Task GetHalfPeriodAsync_WithStoredRow_ReturnsOneBeat()
    {
        // Arrange
        _repository
            .Setup(r => r.GetAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TrackAnalysisEntity { Bpm = 128, BpmConfidence = 0.8 });

        // Act
        TimeSpan result = await _provider.GetHalfPeriodAsync(42, CancellationToken.None);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(60.0 / 128), result);
        _repository.Verify(r => r.GetAsync(42, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "missing_row_gives_default_half_period")]
    public async Task GetHalfPeriodAsync_WithoutRow_ReturnsDefault()
    {
        // Arrange
        _repository
            .Setup(r => r.GetAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TrackAnalysisEntity?)null);

        // Act
        TimeSpan result = await _provider.GetHalfPeriodAsync(7, CancellationToken.None);

        // Assert
        Assert.Equal(HaloTempoPolicy.DefaultHalfPeriod, result);
    }

    [Fact(DisplayName = "repository_failure_gives_default_half_period")]
    public async Task GetHalfPeriodAsync_WhenRepositoryThrows_ReturnsDefault()
    {
        // Arrange
        _repository
            .Setup(r => r.GetAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        // Act
        TimeSpan result = await _provider.GetHalfPeriodAsync(7, CancellationToken.None);

        // Assert
        Assert.Equal(HaloTempoPolicy.DefaultHalfPeriod, result);
    }

    [Theory(DisplayName = "invalid_track_id_skips_the_read")]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task GetHalfPeriodAsync_WithInvalidTrackId_ReturnsDefaultWithoutReading(long trackId)
    {
        // Arrange
        // Act
        TimeSpan result = await _provider.GetHalfPeriodAsync(trackId, CancellationToken.None);

        // Assert
        Assert.Equal(HaloTempoPolicy.DefaultHalfPeriod, result);
        _repository.Verify(r => r.GetAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "cancelled_token_propagates_cancellation")]
    public async Task GetHalfPeriodAsync_WithCancelledToken_ThrowsOperationCanceled()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _provider.GetHalfPeriodAsync(7, cts.Token));
    }
}