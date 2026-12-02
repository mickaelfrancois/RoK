using NAudio.Dsp;
using Rok.Shared.Extensions;

namespace Rok.Infrastructure.Player;

public class EqualizerBand(float frequency, float bandwidth, int channels)
{
    public float Frequency { get; set; } = frequency;
    public float Gain { get; set; } = 0f;
    public float Bandwidth { get; set; } = bandwidth;

    private const float MaxFrequencyRatio = 0.45f;

    private readonly BiQuadFilter[] _filters = new BiQuadFilter[channels];
    private bool _bypassed;

    public void SetGain(float gain, int sampleRate)
    {
        Gain = gain;
        _bypassed = Frequency >= MaxFrequencyRatio * sampleRate;

        if (_bypassed)
            return;

        for (int i = 0; i < channels; i++)
        {
            if (Gain.EqualsZero())
            {
                _filters[i] = BiQuadFilter.PeakingEQ(sampleRate, Frequency, Bandwidth, 0);
            }
            else
            {
                _filters[i] = BiQuadFilter.PeakingEQ(sampleRate, Frequency, Bandwidth, Gain);
            }
        }
    }

    /// <summary>Filters <paramref name="sample"/>; a band too close to the Nyquist frequency is left out, since NAudio refuses or destabilises its filter.</summary>
    public float Transform(float sample, int channel)
    {
        if (_bypassed)
            return sample;

        return _filters[channel].Transform(sample);
    }
}