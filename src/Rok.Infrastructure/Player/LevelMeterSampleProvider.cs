using System.Diagnostics;
using NAudio.Wave;
using Rok.Application.Player;
using Rok.Infrastructure.Player.Output;

namespace Rok.Infrastructure.Player;

/// <summary>
/// Passive meter at the end of a render chain. It never writes into the buffer, so the output stays bit-exact.
/// It closes a window every <see cref="WindowSeconds"/> and stores its RMS and low-band RMS in a fixed ring,
/// stamped with the instant that window will be heard (read time plus the output latency).
/// The rendering thread allocates nothing and takes no lock; another thread reads the level heard "now" with <c>TryRead</c>.
/// The signal is averaged to mono, so a left/right opposite pair reads as silence.
/// </summary>
internal sealed class LevelMeterSampleProvider : ISampleProvider
{
    /// <summary>Length of one measurement window.</summary>
    internal const double WindowSeconds = 0.02;

    /// <summary>Cutoff of the one-pole low-pass that isolates the bass.</summary>
    internal const double BassCutoffHz = 150;

    /// <summary>Number of windows kept, enough to cover the output latency plus a read block.</summary>
    internal const int RingSize = 64;

    /// <summary>Age past which the newest window is no longer heard (paused or stopped output).</summary>
    internal static readonly TimeSpan StaleAfter = TimeSpan.FromMilliseconds(250);

    /// <summary>Delay between a read and the moment the audio is heard.</summary>
    internal static readonly TimeSpan HeardDelay = TimeSpan.FromMilliseconds(WasapiOutputFactory.LatencyMilliseconds);

    private readonly ISampleProvider _source;
    private readonly int _channels;
    private readonly int _windowFrames;
    private readonly double _ticksPerFrame;
    private readonly float _lowPassAlpha;
    private readonly long _heardDelayTicks;
    private readonly long _staleTicks;
    private readonly float[] _rms = new float[RingSize];
    private readonly float[] _bass = new float[RingSize];
    private readonly long[] _heardAt = new long[RingSize];
    private long _windowCount;
    private int _framesInWindow;
    private double _sumSquares;
    private double _bassSumSquares;
    private float _lowPass;

    public LevelMeterSampleProvider(ISampleProvider source)
    {
        _source = source;
        _channels = source.WaveFormat.Channels;
        int sampleRate = source.WaveFormat.SampleRate;
        _windowFrames = Math.Max(1, (int)Math.Round(WindowSeconds * sampleRate));
        _ticksPerFrame = (double)Stopwatch.Frequency / sampleRate;
        _lowPassAlpha = (float)(1.0 - Math.Exp(-2.0 * Math.PI * BassCutoffHz / sampleRate));
        _heardDelayTicks = (long)(HeardDelay.TotalSeconds * Stopwatch.Frequency);
        _staleTicks = (long)(StaleAfter.TotalSeconds * Stopwatch.Frequency);
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public int Read(Span<float> buffer)
    {
        long readTimestamp = Stopwatch.GetTimestamp();
        int read = _source.Read(buffer);

        Process(buffer[..read], readTimestamp);

        return read;
    }

    /// <summary>Measures <paramref name="samples"/>, read at <paramref name="readTimestamp"/> (<see cref="Stopwatch"/> ticks).</summary>
    internal void Process(ReadOnlySpan<float> samples, long readTimestamp)
    {
        int frames = samples.Length / _channels;

        for (int frame = 0; frame < frames; frame++)
        {
            int offset = frame * _channels;
            float sum = 0f;

            for (int channel = 0; channel < _channels; channel++)
                sum += samples[offset + channel];

            float mono = sum / _channels;

            _lowPass += _lowPassAlpha * (mono - _lowPass);
            _sumSquares += mono * mono;
            _bassSumSquares += _lowPass * _lowPass;
            _framesInWindow++;

            if (_framesInWindow >= _windowFrames)
                CloseWindow(readTimestamp + (long)((frame + 1) * _ticksPerFrame) + _heardDelayTicks);
        }
    }

    /// <summary>Gets the level of the most recent window already heard at <paramref name="nowTimestamp"/> (<see cref="Stopwatch"/> ticks).</summary>
    /// <returns><see langword="false"/> when nothing is heard yet or the newest window is stale.</returns>
    internal bool TryRead(long nowTimestamp, out AudioLevel level)
    {
        level = default;
        long count = Volatile.Read(ref _windowCount);

        if (count == 0)
            return false;

        if (Interlocked.Read(ref _heardAt[(int)((count - 1) % RingSize)]) < nowTimestamp - _staleTicks)
            return false;

        long oldest = Math.Max(0, count - RingSize);

        for (long index = count - 1; index >= oldest; index--)
        {
            int slot = (int)(index % RingSize);

            if (Interlocked.Read(ref _heardAt[slot]) > nowTimestamp)
                continue;

            level = new AudioLevel(Volatile.Read(ref _rms[slot]), Volatile.Read(ref _bass[slot]));

            return true;
        }

        return false;
    }

    /// <summary>Gets the level heard right now.</summary>
    internal bool TryRead(out AudioLevel level)
    {
        return TryRead(Stopwatch.GetTimestamp(), out level);
    }

    private void CloseWindow(long heardAt)
    {
        int slot = (int)(_windowCount % RingSize);

        Volatile.Write(ref _rms[slot], Math.Min(1f, (float)Math.Sqrt(_sumSquares / _framesInWindow)));
        Volatile.Write(ref _bass[slot], Math.Min(1f, (float)Math.Sqrt(_bassSumSquares / _framesInWindow)));
        Interlocked.Exchange(ref _heardAt[slot], heardAt);
        Volatile.Write(ref _windowCount, _windowCount + 1);

        _framesInWindow = 0;
        _sumSquares = 0;
        _bassSumSquares = 0;
    }
}