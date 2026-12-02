using Rok.Application.Features.LibraryHealth.Services;

namespace Rok.ApplicationTests.Features.LibraryHealth;

public class BestQualityPickerTests
{
    [Fact(DisplayName = "flac_beats_higher_bitrate_mp3")]
    public void Pick_FlacAndHigherBitrateMp3_ReturnsFlac()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, file: "a.mp3", bitrate: 320),
            HealthRows.Track(2, file: "a.FLAC", bitrate: 100)
        };

        var best = BestQualityPicker.Pick(tracks);

        Assert.Equal(2, best);
    }

    [Fact(DisplayName = "higher_bitrate_wins_then_larger_size")]
    public void Pick_SameFormat_OrdersByBitrateThenSize()
    {
        var byBitrate = new[]
        {
            HealthRows.Track(1, bitrate: 128, size: 9_000_000),
            HealthRows.Track(2, bitrate: 256, size: 1_000_000)
        };
        var bySize = new[]
        {
            HealthRows.Track(3, bitrate: 256, size: 1_000_000),
            HealthRows.Track(4, bitrate: 256, size: 2_000_000)
        };

        Assert.Equal(2, BestQualityPicker.Pick(byBitrate));
        Assert.Equal(4, BestQualityPicker.Pick(bySize));
    }

    [Fact(DisplayName = "identical_quality_marks_no_best_file")]
    public void Pick_IdenticalQuality_ReturnsNull()
    {
        var tracks = new[]
        {
            HealthRows.Track(1, bitrate: 320, size: 8_000_000),
            HealthRows.Track(2, bitrate: 320, size: 8_000_000)
        };

        var best = BestQualityPicker.Pick(tracks);

        Assert.Null(best);
    }
}