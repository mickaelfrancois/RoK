using Rok.Services;
using Windows.UI;

namespace Rok.PresentationTests.Services;

public class SpotlightColorTests
{
    [Fact(DisplayName = "near_black_colour_is_lifted_and_keeps_its_hue")]
    public void FromDominant_WithNearBlack_RaisesLightnessAndKeepsHue()
    {
        // Arrange
        Color dominant = Color.FromArgb(255, 0x30, 0x18, 0x18);

        // Act
        Color result = SpotlightColor.FromDominant(dominant);

        // Assert
        Assert.True(GetLightness(result) >= 0.6 - 0.005);
        Assert.InRange(Math.Abs(GetHue(result) - GetHue(dominant)), 0, 2);
    }

    [Fact(DisplayName = "bright_saturated_colour_is_unchanged")]
    public void FromDominant_WithBrightColour_ReturnsSameColour()
    {
        // Arrange
        Color dominant = Color.FromArgb(255, 0xFF, 0x80, 0x80);

        // Act
        Color result = SpotlightColor.FromDominant(dominant);

        // Assert
        Assert.Equal(dominant, result);
    }

    [Theory(DisplayName = "grey_colour_stays_grey")]
    [InlineData(0x20)]
    [InlineData(0x80)]
    [InlineData(0xE0)]
    public void FromDominant_WithGrey_StaysGrey(byte level)
    {
        // Arrange
        Color dominant = Color.FromArgb(255, level, level, level);

        // Act
        Color result = SpotlightColor.FromDominant(dominant);

        // Assert
        Assert.Equal(result.R, result.G);
        Assert.Equal(result.G, result.B);
    }

    [Fact(DisplayName = "result_is_always_opaque")]
    public void FromDominant_WithTranslucentColour_ReturnsOpaqueColour()
    {
        // Arrange
        Color dominant = Color.FromArgb(80, 0x30, 0x18, 0x18);

        // Act
        Color result = SpotlightColor.FromDominant(dominant);

        // Assert
        Assert.Equal(255, result.A);
    }

    private static double GetLightness(Color color)
    {
        double max = Math.Max(color.R, Math.Max(color.G, color.B)) / 255.0;
        double min = Math.Min(color.R, Math.Min(color.G, color.B)) / 255.0;

        return (max + min) / 2;
    }

    private static double GetHue(Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double delta = max - Math.Min(r, Math.Min(g, b));

        if (delta == 0)
            return 0;

        double hue = max == r ? (g - b) / delta % 6 : max == g ? ((b - r) / delta) + 2 : ((r - g) / delta) + 4;
        hue *= 60;

        return hue < 0 ? hue + 360 : hue;
    }
}