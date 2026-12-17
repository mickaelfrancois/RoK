using System.Diagnostics;
using NAudio.Wave;
using Rok.Application.Player;
using Rok.Infrastructure.Player;

namespace Rok.Infrastructure.UnitTests.Player;

public class LevelMeterSampleProviderTests
{
    private const int SampleRate = 48000;
    private const int WindowFrames = 960;
    private const long ReadTimestamp = 1_000_000;

    private static readonly long WindowTicks = (long)(LevelMeterSampleProvider.WindowSeconds * Stopwatch.Frequency);
    private static readonly long DelayTicks = (long)(LevelMeterSampleProvider.HeardDelay.TotalSeconds * Stopwatch.Frequency);
    private static readonly long StaleTicks = (long)(LevelMeterSampleProvider.StaleAfter.TotalSeconds * Stopwatch.Frequency);

    [Fact(DisplayName = "sine_1khz_reads_rms_of_amplitude_over_root_two_with_almost_no_bass")]
    public void Process_Sine1kHz_ReadsRmsAndAlmostNoBass()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(1);
        float[] samples = Sine(1000, 0.5f, WindowFrames * 4, 1);

        // Act
        sut.Process(samples, ReadTimestamp);

        // Assert
        Assert.True(sut.TryRead(ReadTimestamp + DelayTicks + (4 * WindowTicks), out AudioLevel level));
        Assert.Equal(0.5f / MathF.Sqrt(2f), level.Rms, 0.0035f);
        Assert.True(level.Bass < level.Rms * 0.25f);
    }

    [Fact(DisplayName = "sine_60hz_reads_bass_close_to_rms")]
    public void Process_Sine60Hz_ReadsBassCloseToRms()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(1);
        float[] samples = Sine(60, 0.5f, SampleRate, 1);

        // Act
        sut.Process(samples, ReadTimestamp);

        // Assert
        Assert.True(sut.TryRead(ReadTimestamp + DelayTicks + (60 * WindowTicks), out AudioLevel level));
        Assert.Equal(0.5f / MathF.Sqrt(2f), level.Rms, 0.01f);
        Assert.InRange(level.Bass, level.Rms * 0.85f, level.Rms * 1.05f);
    }

    [Fact(DisplayName = "silence_reads_zero_rms_and_zero_bass")]
    public void Process_Silence_ReadsZero()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(2);

        // Act
        sut.Process(new float[WindowFrames * 2 * 3], ReadTimestamp);

        // Assert
        Assert.True(sut.TryRead(ReadTimestamp + DelayTicks + (3 * WindowTicks), out AudioLevel level));
        Assert.Equal(0f, level.Rms);
        Assert.Equal(0f, level.Bass);
    }

    [Fact(DisplayName = "opposite_stereo_channels_cancel_out_to_a_zero_level")]
    public void Process_OppositeStereoChannels_ReadsZero()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(2);
        float[] samples = new float[WindowFrames * 2 * 2];

        for (int i = 0; i < samples.Length; i += 2)
        {
            samples[i] = 0.7f;
            samples[i + 1] = -0.7f;
        }

        // Act
        sut.Process(samples, ReadTimestamp);

        // Assert
        Assert.True(sut.TryRead(ReadTimestamp + DelayTicks + (2 * WindowTicks), out AudioLevel level));
        Assert.Equal(0f, level.Rms);
        Assert.Equal(0f, level.Bass);
    }

    [Fact(DisplayName = "block_of_several_windows_publishes_one_window_each_spaced_by_one_window")]
    public void Process_BlockOfSeveralWindows_PublishesEachWindowAtItsOwnHeardInstant()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(1);

        // Act
        sut.Process(StepDc(5), ReadTimestamp);

        // Assert
        long margin = WindowTicks / 4;

        for (int k = 0; k < 5; k++)
        {
            Assert.True(sut.TryRead(ReadTimestamp + DelayTicks + ((k + 1) * WindowTicks) + margin, out AudioLevel level));
            Assert.Equal(0.1f * (k + 1), level.Rms, 0.0001f);
        }
    }

    [Fact(DisplayName = "window_split_across_two_blocks_closes_once_with_the_same_value_as_one_block")]
    public void Process_WindowSplitAcrossTwoBlocks_ClosesOnceWithSameValue()
    {
        // Arrange
        float[] samples = Sine(440, 0.6f, WindowFrames, 1);
        LevelMeterSampleProvider whole = Meter(1);
        LevelMeterSampleProvider split = Meter(1);
        long now = ReadTimestamp + DelayTicks + (3 * WindowTicks);

        // Act
        whole.Process(samples, ReadTimestamp);
        split.Process(samples.AsSpan(0, 400), ReadTimestamp);
        bool readBeforeClose = split.TryRead(now, out _);
        split.Process(samples.AsSpan(400), ReadTimestamp);

        // Assert
        Assert.False(readBeforeClose);
        Assert.True(whole.TryRead(now, out AudioLevel expected));
        Assert.True(split.TryRead(now, out AudioLevel actual));
        Assert.Equal(expected, actual);
    }

    [Fact(DisplayName = "read_before_the_output_latency_has_elapsed_returns_nothing")]
    public void TryRead_BeforeHeardDelay_ReturnsFalse()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(1);
        sut.Process(StepDc(3), ReadTimestamp);

        // Act
        bool heard = sut.TryRead(ReadTimestamp, out _);

        // Assert
        Assert.False(heard);
    }

    [Fact(DisplayName = "read_at_a_window_heard_instant_returns_that_window_not_the_latest_written")]
    public void TryRead_AtHeardInstantOfWindow_ReturnsThatWindow()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(1);
        sut.Process(StepDc(5), ReadTimestamp);
        long now = ReadTimestamp + DelayTicks + (2 * WindowTicks) + (WindowTicks / 4);

        // Act
        bool heard = sut.TryRead(now, out AudioLevel level);

        // Assert
        Assert.True(heard);
        Assert.Equal(0.2f, level.Rms, 0.0001f);
    }

    [Fact(DisplayName = "read_long_after_the_last_window_returns_nothing_as_the_level_is_stale")]
    public void TryRead_LongAfterLastWindow_ReturnsFalse()
    {
        // Arrange
        LevelMeterSampleProvider sut = Meter(1);
        sut.Process(StepDc(2), ReadTimestamp);
        long lastHeard = ReadTimestamp + DelayTicks + (2 * WindowTicks);

        // Act
        bool justBeforeStale = sut.TryRead(lastHeard + StaleTicks - WindowTicks, out _);
        bool stale = sut.TryRead(lastHeard + StaleTicks + WindowTicks, out _);

        // Assert
        Assert.True(justBeforeStale);
        Assert.False(stale);
    }

    [Fact(DisplayName = "ring_overrun_keeps_reading_the_latest_eligible_window_without_error")]
    public void TryRead_RingOverrun_ReadsLatestEligibleWindow()
    {
        // Arrange
        const int windows = 100;
        LevelMeterSampleProvider sut = Meter(1);
        float[] samples = new float[WindowFrames * windows];

        for (int k = 0; k < windows; k++)
            Array.Fill(samples, 0.005f * (k + 1), k * WindowFrames, WindowFrames);

        sut.Process(samples, ReadTimestamp);
        long margin = WindowTicks / 4;

        // Act
        bool newest = sut.TryRead(ReadTimestamp + DelayTicks + (windows * WindowTicks) + margin, out AudioLevel newestLevel);
        bool retained = sut.TryRead(ReadTimestamp + DelayTicks + (70 * WindowTicks) + margin, out AudioLevel retainedLevel);

        // Assert
        Assert.True(newest);
        Assert.Equal(0.5f, newestLevel.Rms, 0.0001f);
        Assert.True(retained);
        Assert.Equal(0.005f * 70, retainedLevel.Rms, 0.0001f);
    }

    [Fact(DisplayName = "read_allocates_nothing_after_warm_up")]
    public void Read_AfterWarmUp_AllocatesNothing()
    {
        // Arrange
        LevelMeterSampleProvider sut = new(new SineProvider(2));
        float[] buffer = new float[1000 * 2];

        for (int i = 0; i < 50; i++)
            sut.Read(buffer);

        // Act
        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int i = 0; i < 1000; i++)
            sut.Read(buffer);

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert
        Assert.Equal(0, allocated);
    }

    [Fact(DisplayName = "read_leaves_the_buffer_identical_to_the_source")]
    public void Read_LeavesBufferIdenticalToSource()
    {
        // Arrange
        LevelMeterSampleProvider sut = new(new SineProvider(2));
        SineProvider reference = new(2);
        float[] measured = new float[4096 * 2];
        float[] expected = new float[4096 * 2];

        // Act
        int read = sut.Read(measured);
        reference.Read(expected);

        // Assert
        Assert.Equal(measured.Length, read);
        Assert.Equal(expected, measured);
    }

    private static LevelMeterSampleProvider Meter(int channels)
    {
        return new LevelMeterSampleProvider(new SineProvider(channels));
    }

    private static float[] StepDc(int windows)
    {
        float[] samples = new float[WindowFrames * windows];

        for (int k = 0; k < windows; k++)
            Array.Fill(samples, 0.1f * (k + 1), k * WindowFrames, WindowFrames);

        return samples;
    }

    private static float[] Sine(double frequency, float amplitude, int frames, int channels)
    {
        float[] samples = new float[frames * channels];

        for (int frame = 0; frame < frames; frame++)
        {
            float value = amplitude * (float)Math.Sin(2 * Math.PI * frequency * frame / SampleRate);

            for (int channel = 0; channel < channels; channel++)
                samples[(frame * channels) + channel] = value;
        }

        return samples;
    }

    private sealed class SineProvider(int channels) : ISampleProvider
    {
        private long _frame;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, channels);

        public int Read(Span<float> buffer)
        {
            int frames = buffer.Length / channels;

            for (int i = 0; i < frames; i++)
            {
                float value = 0.4f * MathF.Sin(2f * MathF.PI * 220f * _frame++ / SampleRate);

                for (int channel = 0; channel < channels; channel++)
                    buffer[(i * channels) + channel] = value;
            }

            return frames * channels;
        }
    }
}