using Rok.Application.Player;

namespace Rok.Services;

/// <summary>Shadow parameters of the idle halo for one displayed frame.</summary>
/// <param name="BlurRadius">Blur radius of the halo shadow.</param>
/// <param name="ShadowOpacity">Opacity of the halo shadow.</param>
public readonly record struct HaloFrame(float BlurRadius, float ShadowOpacity);

/// <summary>
/// Turns the live audio level into the halo blur and opacity, frame after frame.
/// Pure and deterministic: time is given by the caller, nothing here touches the UI.
/// </summary>
public sealed class HaloPulse
{
    public const float MinBlur = 24f;
    public const float MaxBlur = 64f;
    public const float MinOpacity = 0.6f;
    public const float MaxOpacity = 1f;

    public const float BreathMinBlur = 30f;
    public const float BreathMaxBlur = 56f;
    public const float BreathMinOpacity = 0.85f;
    public const float BreathMaxOpacity = 1f;
    public const double BreathPeriodSeconds = 4;

    public const double AttackSeconds = 0.04;
    public const double ReleaseSeconds = 0.3;

    /// <summary>Width of the dB window below the running peak that maps to the 0..1 intensity.</summary>
    public const double RangeDb = 18;

    /// <summary>How fast the running peak falls back, in dB per second.</summary>
    public const double PeakDecayDbPerSecond = 4;

    /// <summary>Below this level (dB) the signal counts as silence.</summary>
    public const double SilenceDb = -60;

    /// <summary>Weight of the full band level against the bass level when both drive the halo.</summary>
    public const double RmsWeight = 0.8;

    private double _rmsPeakDb = SilenceDb;
    private double _bassPeakDb = SilenceDb;
    private double _blur;
    private double _opacity;
    private TimeSpan _lastNow;
    private bool _isStarted;

    /// <summary>Computes the next frame.</summary>
    /// <param name="level">The level heard now, or <see langword="null"/> when nothing is heard.</param>
    /// <param name="now">Time of the frame, on any monotonic clock chosen by the caller.</param>
    public HaloFrame Next(AudioLevel? level, TimeSpan now)
    {
        double dt = _isStarted ? Math.Max(0, (now - _lastNow).TotalSeconds) : 0;

        _lastNow = now;

        (double targetBlur, double targetOpacity) = level is AudioLevel heard
            ? GetLiveTarget(heard, dt)
            : GetBreathingTarget(now);

        if (!_isStarted)
        {
            _blur = targetBlur;
            _opacity = targetOpacity;
            _isStarted = true;
        }
        else
        {
            _blur = Smooth(_blur, targetBlur, dt);
            _opacity = Smooth(_opacity, targetOpacity, dt);
        }

        return new HaloFrame(
            (float)Math.Clamp(_blur, MinBlur, MaxBlur),
            (float)Math.Clamp(_opacity, MinOpacity, MaxOpacity));
    }

    private (double Blur, double Opacity) GetLiveTarget(AudioLevel level, double dt)
    {
        double rms = Normalize(level.Rms, ref _rmsPeakDb, dt);
        double bass = Normalize(level.Bass, ref _bassPeakDb, dt);
        double intensity = Math.Clamp(Math.Max(bass, RmsWeight * rms), 0, 1);

        return (
            MinBlur + (intensity * (MaxBlur - MinBlur)),
            MinOpacity + (intensity * (MaxOpacity - MinOpacity)));
    }

    private static (double Blur, double Opacity) GetBreathingTarget(TimeSpan now)
    {
        double phase = 2 * Math.PI * now.TotalSeconds / BreathPeriodSeconds;
        double wave = 0.5 - (0.5 * Math.Cos(phase));

        if (!double.IsFinite(wave))
            wave = 0;

        return (
            BreathMinBlur + (wave * (BreathMaxBlur - BreathMinBlur)),
            BreathMinOpacity + (wave * (BreathMaxOpacity - BreathMinOpacity)));
    }

    private static double Normalize(float amplitude, ref double peakDb, double dt)
    {
        double value = float.IsFinite(amplitude) && amplitude > 0 ? amplitude : 0;
        double db = value > 0 ? Math.Max(20 * Math.Log10(value), SilenceDb) : SilenceDb;

        peakDb = db > peakDb ? db : Math.Max(peakDb - (PeakDecayDbPerSecond * dt), Math.Max(db, SilenceDb));

        if (db <= SilenceDb)
            return 0;

        return Math.Clamp((db - (peakDb - RangeDb)) / RangeDb, 0, 1);
    }

    private static double Smooth(double current, double target, double dt)
    {
        double tau = target > current ? AttackSeconds : ReleaseSeconds;
        double alpha = 1 - Math.Exp(-dt / tau);

        return current + ((target - current) * alpha);
    }
}