namespace Rok.Services;

/// <summary>
/// Turns an album dominant colour into a colour bright enough to glow on a dark backdrop.
/// </summary>
public static class SpotlightColor
{
    private const double MinLightness = 0.6;
    private const double MinSaturation = 0.5;
    private const double GreySaturation = 0.05;

    /// <summary>
    /// Keeps the hue of <paramref name="color"/> and raises its lightness to at least 0.6 and its saturation
    /// to at least 0.5. A grey stays grey. The result is always opaque.
    /// </summary>
    public static Windows.UI.Color FromDominant(Windows.UI.Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        double lightness = (max + min) / 2;
        double saturation = delta == 0 ? 0 : delta / (1 - Math.Abs((2 * lightness) - 1));
        double hue = GetHue(r, g, b, max, delta);

        lightness = Math.Max(lightness, MinLightness);

        if (saturation >= GreySaturation)
            saturation = Math.Max(saturation, MinSaturation);

        return FromHsl(hue, Math.Min(saturation, 1), lightness);
    }

    private static double GetHue(double r, double g, double b, double max, double delta)
    {
        if (delta == 0)
            return 0;

        double hue;

        if (max == r)
            hue = (g - b) / delta % 6;
        else if (max == g)
            hue = ((b - r) / delta) + 2;
        else
            hue = ((r - g) / delta) + 4;

        hue *= 60;

        return hue < 0 ? hue + 360 : hue;
    }

    private static Windows.UI.Color FromHsl(double hue, double saturation, double lightness)
    {
        double chroma = (1 - Math.Abs((2 * lightness) - 1)) * saturation;
        double x = chroma * (1 - Math.Abs((hue / 60 % 2) - 1));
        double m = lightness - (chroma / 2);

        (double r, double g, double b) = (hue / 60) switch
        {
            < 1 => (chroma, x, 0d),
            < 2 => (x, chroma, 0d),
            < 3 => (0d, chroma, x),
            < 4 => (0d, x, chroma),
            < 5 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };

        return Windows.UI.Color.FromArgb(255, ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    private static byte ToByte(double value)
    {
        return (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }
}