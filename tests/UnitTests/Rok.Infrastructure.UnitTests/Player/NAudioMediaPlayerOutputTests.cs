using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NAudio.Wave;
using Rok.Application.Dto;
using Rok.Application.Player;
using Rok.Application.Player.Output;
using Rok.Infrastructure.Player;
using Rok.Infrastructure.Player.Output;

namespace Rok.Infrastructure.UnitTests.Player;

public sealed class NAudioMediaPlayerOutputTests : IDisposable
{
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    private readonly FakeOutputFactory _factory = new();
    private readonly Mock<IAudioFormatProbe> _probe = new();
    private readonly TestWaveFile _first = TestWaveFile.CreateSilence(2);
    private readonly TestWaveFile _second = TestWaveFile.CreateSilence(2);
    private readonly NAudioMediaPlayer _sut;

    public NAudioMediaPlayerOutputTests()
    {
        _probe.Setup(p => p.GetBitsPerSample(It.IsAny<string>())).Returns(16);
        _sut = new NAudioMediaPlayer(NullLogger<NAudioMediaPlayer>.Instance, Mock.Of<IHttpClientFactory>(), _factory, _probe.Object);
    }

    public void Dispose()
    {
        _sut.Dispose();
        _first.Dispose();
        _second.Dispose();
    }

    private static TrackDto Track(long id, TestWaveFile file) => new() { Id = id, Title = $"t{id}", MusicFile = file.Path };

    private static Task<T> WaitAsync<T>(TaskCompletionSource<T> source) => source.Task.WaitAsync(EventTimeout);

    [Fact(DisplayName = "playback_stopped_with_exception_raises_output_lost_not_media_ended")]
    public async Task PlaybackStoppedWithException_RaisesOutputLost_NotMediaEnded()
    {
        // Arrange
        TaskCompletionSource<OutputLostEventArgs> lost = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool mediaEnded = false;
        _sut.OnOutputLost += (_, e) => lost.TrySetResult(e);
        _sut.OnMediaEnded += (_, _) => mediaEnded = true;
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        FakeWavePlayer player = _factory.LastPlayer;

        // Act
        player.RaiseStopped(new COMException("device invalidated", unchecked((int)0x88890004)));
        OutputLostEventArgs args = await WaitAsync(lost);

        // Assert
        Assert.True(args.WasPlaying);
        Assert.True(args.WasOnPreferred);
        Assert.False(mediaEnded);
        Assert.True(player.IsDisposed);
        Assert.False(_sut.OutputState.IsOpen);
    }

    [Fact(DisplayName = "playback_stopped_without_exception_raises_media_ended_off_the_render_thread")]
    public async Task PlaybackStoppedWithoutException_RaisesMediaEnded_OffTheEmittingThread()
    {
        // Arrange
        TaskCompletionSource<int> ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _sut.OnMediaEnded += (_, _) => ended.TrySetResult(Environment.CurrentManagedThreadId);
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        int emittingThread = Environment.CurrentManagedThreadId;

        // Act
        _factory.LastPlayer.RaiseStopped(null);
        int handlingThread = await WaitAsync(ended);

        // Assert
        Assert.NotEqual(emittingThread, handlingThread);
    }

    [Fact(DisplayName = "set_output_target_while_playing_reopens_at_same_position")]
    public void SetOutputTarget_WhilePlaying_ReopensAtSamePosition()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        _sut.SetPosition(1);
        FakeWavePlayer previous = _factory.LastPlayer;
        AudioOutputTarget target = new("dac", EAudioOutputMode.Shared);

        // Act
        _sut.SetOutputTarget(target);

        // Assert
        Assert.Equal(2, _factory.Opened.Count);
        Assert.Equal(target, _factory.Opened[^1].Target);
        Assert.True(previous.IsDisposed);
        Assert.Equal(PlaybackState.Playing, _factory.LastPlayer.PlaybackState);
        Assert.Equal(1, _sut.Position, precision: 1);
    }

    [Theory(DisplayName = "late_playback_stopped_from_a_replaced_output_is_ignored")]
    [InlineData(false)]
    [InlineData(true)]
    public void LatePlaybackStopped_FromReplacedOutput_IsIgnored(bool withException)
    {
        // Arrange
        bool mediaEnded = false;
        bool outputLost = false;
        _sut.OnMediaEnded += (_, _) => mediaEnded = true;
        _sut.OnOutputLost += (_, _) => outputLost = true;
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        FakeWavePlayer previous = _factory.LastPlayer;
        _sut.SetOutputTarget(new AudioOutputTarget("dac", EAudioOutputMode.Shared));
        FakeWavePlayer current = _factory.LastPlayer;

        // Act
        _sut.HandleOutputStopped(previous, withException ? new COMException("gone", unchecked((int)0x88890004)) : null);

        // Assert
        Assert.False(mediaEnded);
        Assert.False(outputLost);
        Assert.False(current.IsDisposed);
        Assert.True(_sut.OutputState.IsOpen);
    }

    [Fact(DisplayName = "set_output_target_while_paused_reopens_lazily_on_play")]
    public void SetOutputTarget_WhilePaused_ReopensLazilyOnPlay()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        _sut.Pause();
        FakeWavePlayer previous = _factory.LastPlayer;

        // Act
        _sut.SetOutputTarget(new AudioOutputTarget("dac", EAudioOutputMode.Shared));
        int opensWhilePaused = _factory.Opened.Count;
        _sut.Play();

        // Assert
        Assert.True(previous.IsDisposed);
        Assert.Equal(1, opensWhilePaused);
        Assert.Equal(2, _factory.Opened.Count);
        Assert.Equal(PlaybackState.Playing, _factory.LastPlayer.PlaybackState);
    }

    [Fact(DisplayName = "exclusive_fallback_is_reported_and_next_track_retries_exclusive")]
    public void ExclusiveFallback_IsReported_AndNextTrackRetriesExclusive()
    {
        // Arrange
        _factory.FallbackReason = EExclusiveFallbackReason.DeviceBusy;
        _sut.SetOutputTarget(new AudioOutputTarget(string.Empty, EAudioOutputMode.Exclusive));

        // Act
        _sut.SetTrack(Track(1, _first), 1f);
        EExclusiveFallbackReason? reported = _sut.OutputState.FallbackReason;
        _sut.SetTrack(Track(2, _second), 1f);

        // Assert
        Assert.Equal(EExclusiveFallbackReason.DeviceBusy, reported);
        Assert.Equal(2, _factory.Opened.Count);
        Assert.All(_factory.Opened, open => Assert.Equal(EAudioOutputMode.Exclusive, open.Target.Mode));
        Assert.Equal(16, _factory.Opened[^1].NativeBits);
    }

    [Fact(DisplayName = "queue_next_track_is_refused_while_in_shared_fallback")]
    public void QueueNextTrack_IsRefused_WhileInSharedFallback()
    {
        // Arrange
        _factory.FallbackReason = EExclusiveFallbackReason.FormatRefused;
        _sut.SetOutputTarget(new AudioOutputTarget(string.Empty, EAudioOutputMode.Exclusive));
        _sut.SetTrack(Track(1, _first), 1f);

        // Act
        bool queued = _sut.QueueNextTrack(Track(2, _second), 1f);

        // Assert
        Assert.False(queued);
    }

    [Theory(DisplayName = "queue_next_track_is_refused_when_exclusive_format_cannot_chain")]
    [InlineData(24, false)]
    [InlineData(16, true)]
    public void QueueNextTrack_FollowsExclusiveChainingRule(int nextBits, bool expected)
    {
        // Arrange
        _factory.ExclusiveFormat = ExclusiveFormatLadder.Candidates(44100, 2, 16)[0];
        _sut.SetOutputTarget(new AudioOutputTarget(string.Empty, EAudioOutputMode.Exclusive));
        _sut.SetTrack(Track(1, _first), 1f);
        _probe.Setup(p => p.GetBitsPerSample(_second.Path)).Returns(nextBits);

        // Act
        bool queued = _sut.QueueNextTrack(Track(2, _second), 1f);

        // Assert
        Assert.Equal(expected, queued);
    }

    [Fact(DisplayName = "processing_neutrality_flip_raises_output_state_changed")]
    public void NeutralityFlip_RaisesOutputStateChanged_OncePerFlip()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.SetVolume(100);
        List<AudioOutputState> states = [];
        _sut.OnOutputStateChanged += (_, state) => states.Add(state);

        // Act
        _sut.SetVolume(50);
        _sut.SetVolume(40);
        _sut.SetVolume(100);

        // Assert
        Assert.Equal([false, true], states.Select(state => state.IsProcessingNeutral));
    }

    [Fact(DisplayName = "pause_returns_the_current_track_to_its_original_tempo")]

    public void Pause_ReturnsCurrentTrack_ToItsOriginalTempo()

    {

        // Arrange

        using TestWaveFile noise = CreateNoise(10);

        _sut.SetTrack(Track(1, noise), 1f);

        _sut.Play();

        _sut.CurrentTimeStretch!.Start(1.05, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

        float[] buffer = new float[2048];

        _factory.LastSource.Read(buffer.AsSpan());



        // Act

        _sut.Pause();

        int reads = 0;



        while (_sut.CurrentTimeStretch.IsActive && reads++ < 200)

            _factory.LastSource.Read(buffer.AsSpan());



        // Assert

        Assert.False(_sut.CurrentTimeStretch.IsActive);

        Assert.True(reads < 200);

    }



    [Fact(DisplayName = "seek_resets_the_time_stretch_before_moving")]

    public void SetPosition_ResetsTimeStretch_BeforeMoving()

    {

        // Arrange

        using TestWaveFile noise = CreateNoise(10);

        using AudioFileReader expectedReader = new(noise.Path);

        _sut.SetTrack(Track(1, noise), 1f);

        _sut.Play();

        _sut.CurrentTimeStretch!.Start(1.05, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1));

        float[] buffer = new float[2048];

        _factory.LastSource.Read(buffer.AsSpan());

        expectedReader.CurrentTime = TimeSpan.FromSeconds(3);

        float[] expected = new float[512];

        float[] rendered = new float[512];

        expectedReader.Read(expected.AsSpan());



        // Act

        _sut.SetPosition(3);

        int read = _factory.LastSource.Read(rendered.AsSpan());



        // Assert

        Assert.False(_sut.CurrentTimeStretch.IsActive);

        Assert.Equal(expected.Length, read);

        Assert.Equal(expected, rendered);

    }



    private static TestWaveFile CreateNoise(double seconds)

    {

        byte[] data = new byte[(int)(44100 * seconds) * 4];

        new Random(11).NextBytes(data);



        return TestWaveFile.Create(44100, 16, 2, data);

    }



    [Fact(DisplayName = "crossfade_returns_false_when_the_incoming_track_cannot_be_opened")]
    public async Task Crossfade_IncomingTrackCannotBeOpened_ReturnsFalse()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        FakeWavePlayer current = _factory.LastPlayer;
        TrackDto missing = new() { Id = 2, Title = "missing", MusicFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav") };

        // Act
        bool result = await _sut.CrossfadeToAsync(missing, 1f, 1, CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Single(_factory.Opened);
        Assert.False(current.IsDisposed);
        Assert.Equal(PlaybackState.Playing, current.PlaybackState);
    }

    [Fact(DisplayName = "crossfade_returns_false_for_a_zero_duration")]
    public async Task Crossfade_ZeroDuration_ReturnsFalse()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();

        // Act
        bool result = await _sut.CrossfadeToAsync(Track(2, _second), 1f, 0, CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Single(_factory.Opened);
    }

    [Fact(DisplayName = "crossfade_returns_true_once_the_incoming_track_is_promoted")]
    public async Task Crossfade_IncomingTrackPromoted_ReturnsTrue()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        FakeWavePlayer outgoing = _factory.LastPlayer;

        // Act
        bool result = await _sut.CrossfadeToAsync(Track(2, _second), 1f, 0.05, CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(2, _factory.Opened.Count);
        Assert.True(outgoing.IsDisposed);
    }

    [Fact(DisplayName = "volume_set_while_live_is_kept_for_the_next_track")]
    public void SetVolume_WhileLive_IsKeptForTheNextTrack()
    {
        // Arrange
        _sut.SetStream(new RadioStationDto(1, "Test radio", "http://radio.test/stream", null, null, null, null, null, null, DateTime.UtcNow, null));
        _sut.SetVolume(30);
        _sut.Stop();

        // Act
        _sut.SetTrack(Track(1, _first), 1f);

        // Assert
        Assert.False(_sut.OutputState.IsProcessingNeutral);
    }

    [Fact(DisplayName = "a_track_sampled_at_22050_hz_opens_with_the_equalizer_on")]
    public void SetTrack_LowSampleRateWithEqualizer_Opens()
    {
        // Arrange
        using TestWaveFile lowRate = TestWaveFile.Create(22050, 16, 2, new byte[22050 * 4]);
        _sut.SetEqualizerBand(9, 6f);

        // Act
        bool opened = _sut.SetTrack(Track(1, lowRate), 1f);

        // Assert
        Assert.True(opened);
    }

    [Fact(DisplayName = "a_throwing_media_ended_handler_does_not_escape_the_stop_handling")]
    public void HandleOutputStopped_ThrowingMediaEndedHandler_DoesNotEscape()
    {
        // Arrange
        _sut.OnMediaEnded += (_, _) => throw new InvalidOperationException("subscriber failed");
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();

        // Act
        Exception? escaped = Record.Exception(() => _sut.HandleOutputStopped(_factory.LastPlayer, null));

        // Assert
        Assert.Null(escaped);
    }

    [Theory(DisplayName = "a_source_read_failure_ends_the_track_instead_of_losing_the_output")]
    [InlineData(false)]
    [InlineData(true)]
    public void HandleOutputStopped_SourceFailure_RaisesMediaEnded_NotOutputLost(bool mediaFoundationError)
    {
        // Arrange
        bool mediaEnded = false;
        bool outputLost = false;
        _sut.OnMediaEnded += (_, _) => mediaEnded = true;
        _sut.OnOutputLost += (_, _) => outputLost = true;
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        Exception failure = mediaFoundationError ? new COMException("decode failed", unchecked((int)0xC00D36B4)) : new IOException("network share lost");

        // Act
        _sut.HandleOutputStopped(_factory.LastPlayer, failure);

        // Assert
        Assert.True(mediaEnded);
        Assert.False(outputLost);
    }

    [Fact(DisplayName = "a_failed_output_reopen_raises_output_lost_once_and_closes_the_output")]
    public void ReopenOutput_FailedOpen_RaisesOutputLostOnce()
    {
        // Arrange
        int lostCount = 0;
        _sut.OnOutputLost += (_, _) =>
        {
            lostCount++;
            _sut.ReopenOutput();
        };
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        _factory.ThrowOnOpen = true;

        // Act
        _sut.ReopenOutput();

        // Assert
        Assert.Equal(1, lostCount);
        Assert.False(_sut.OutputState.IsOpen);
    }

    [Fact(DisplayName = "crossfade_is_not_promoted_when_the_incoming_output_stopped_during_the_fade")]
    public async Task Crossfade_IncomingOutputStopped_IsNotPromoted()
    {
        // Arrange
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        FakeWavePlayer outgoing = _factory.LastPlayer;
        Task<bool> crossfade = _sut.CrossfadeToAsync(Track(2, _second), 1f, 0.5, CancellationToken.None);
        await WaitForOpenedAsync(2);

        // Act
        _factory.LastPlayer.Stop();
        bool result = await crossfade.WaitAsync(EventTimeout);

        // Assert
        Assert.False(result);
        Assert.False(outgoing.IsDisposed);
        Assert.True(_sut.OutputState.IsOpen);
    }

    [Fact(DisplayName = "crossfade_is_not_promoted_when_a_new_track_was_loaded_during_the_fade")]
    public async Task Crossfade_NewTrackLoadedDuringFade_IsNotPromoted()
    {
        // Arrange
        using TestWaveFile third = TestWaveFile.CreateSilence(2);
        _sut.SetTrack(Track(1, _first), 1f);
        _sut.Play();
        Task<bool> crossfade = _sut.CrossfadeToAsync(Track(2, _second), 1f, 0.5, CancellationToken.None);
        await WaitForOpenedAsync(2);

        // Act
        _sut.SetTrack(Track(3, third), 1f);
        FakeWavePlayer current = _factory.LastPlayer;
        bool result = await crossfade.WaitAsync(EventTimeout);

        // Assert
        Assert.False(result);
        Assert.False(current.IsDisposed);
    }

    private async Task WaitForOpenedAsync(int count)
    {
        Stopwatch elapsed = Stopwatch.StartNew();

        while (_factory.Opened.Count < count && elapsed.Elapsed < EventTimeout)
            await Task.Delay(10);
    }

    [Fact(DisplayName = "try_seek_incoming_returns_false_when_the_reader_throws")]
    public void TrySeekIncoming_ReaderThrows_ReturnsFalse()
    {
        // Arrange
        using ThrowingSeekStream reader = new();

        // Act
        bool result = NAudioMediaPlayer.TrySeekIncoming(reader, 1);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "try_seek_incoming_applies_the_position_on_a_valid_reader")]
    public void TrySeekIncoming_ValidReader_ReturnsTrueAndSeeks()
    {
        // Arrange
        using AudioFileReader reader = new(_first.Path);

        // Act
        bool result = NAudioMediaPlayer.TrySeekIncoming(reader, 1);

        // Assert
        Assert.True(result);
        Assert.Equal(1, reader.CurrentTime.TotalSeconds, precision: 1);
    }

    [Fact(DisplayName = "try_get_level_is_false_when_nothing_is_loaded")]
    public void TryGetLevel_NothingLoaded_ReturnsFalse()
    {
        // Act
        bool result = _sut.TryGetLevel(out AudioLevel level);

        // Assert
        Assert.False(result);
        Assert.Equal(default, level);
    }

    [Fact(DisplayName = "try_get_level_reports_the_level_of_the_pipeline_once_heard")]
    public void TryGetLevel_AfterPipelineRead_ReturnsNonZeroLevel()
    {
        // Arrange
        using TestWaveFile loud = TestWaveFile.Create(44100, 16, 2, LoudStereo(seconds: 1));
        _sut.SetTrack(Track(1, loud), 1f);
        _sut.Play();
        float[] block = new float[44100 / 5 * 2];
        _factory.LastSource.Read(block);
        long heard = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;

        // Act
        bool result = _sut.TryGetLevel(heard, out AudioLevel level);

        // Assert
        Assert.True(result);
        Assert.True(level.Rms > 0.1f);
    }

    [Fact(DisplayName = "try_get_level_is_false_again_after_stop")]
    public void TryGetLevel_AfterStop_ReturnsFalse()
    {
        // Arrange
        using TestWaveFile loud = TestWaveFile.Create(44100, 16, 2, LoudStereo(seconds: 1));
        _sut.SetTrack(Track(1, loud), 1f);
        _sut.Play();
        _factory.LastSource.Read(new float[44100 / 5 * 2]);
        _sut.Stop();

        // Act
        bool result = _sut.TryGetLevel(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2, out _);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "combine_of_one_level_is_the_identity")]
    public void Combine_OneLevel_ReturnsIt()
    {
        // Act
        AudioLevel combined = NAudioMediaPlayer.Combine([new AudioLevel(0.4f, 0.2f)]);

        // Assert
        Assert.Equal(0.4f, combined.Rms, precision: 5);
        Assert.Equal(0.2f, combined.Bass, precision: 5);
    }

    [Fact(DisplayName = "combine_of_two_levels_sums_their_power")]
    public void Combine_TwoLevels_SumsPower()
    {
        // Act
        AudioLevel combined = NAudioMediaPlayer.Combine([new AudioLevel(0.3f, 0.3f), new AudioLevel(0.4f, 0.4f)]);

        // Assert
        Assert.Equal(0.5f, combined.Rms, precision: 5);
        Assert.Equal(0.5f, combined.Bass, precision: 5);
    }

    [Fact(DisplayName = "combine_of_two_full_levels_is_capped_at_one")]
    public void Combine_TwoFullLevels_IsCappedAtOne()
    {
        // Act
        AudioLevel combined = NAudioMediaPlayer.Combine([new AudioLevel(1f, 1f), new AudioLevel(1f, 1f)]);

        // Assert
        Assert.Equal(1f, combined.Rms);
        Assert.Equal(1f, combined.Bass);
    }

    [Fact(DisplayName = "dispose_can_run_twice_without_throwing")]
    public void Dispose_CalledTwice_DoesNotThrow()
    {
        // Act
        Exception? error = Record.Exception(() =>
        {
            _sut.Dispose();
            _sut.Dispose();
        });

        // Assert
        Assert.Null(error);
    }

    private static byte[] LoudStereo(double seconds)
    {
        byte[] data = new byte[(int)(44100 * seconds) * 4];

        for (int i = 0; i < data.Length; i += 2)
        {
            data[i] = 0x00;
            data[i + 1] = 0x40;
        }

        return data;
    }

    private sealed class ThrowingSeekStream : WaveStream
    {
        public override WaveFormat WaveFormat { get; } = new(44100, 16, 2);

        public override long Length => 0;

        public override long Position
        {
            get => 0;
            set => throw new IOException("seek refused");
        }

        public override int Read(byte[] buffer, int offset, int count) => 0;
    }

    private sealed class FakeOutputFactory : IAudioOutputFactory
    {
        public List<(AudioOutputTarget Target, int NativeBits)> Opened { get; } = [];

        public EExclusiveFallbackReason? FallbackReason { get; set; }

        public WaveFormat? ExclusiveFormat { get; set; }

        public FakeWavePlayer LastPlayer { get; private set; } = null!;

        public ISampleProvider LastSource { get; private set; } = null!;

        public bool ThrowOnOpen { get; set; }

        public AudioOutputHandle Open(AudioOutputTarget target, ISampleProvider source, int nativeBitsPerSample)
        {
            if (ThrowOnOpen)
                throw new COMException("no device", unchecked((int)0x80070490));

            Opened.Add((target, nativeBitsPerSample));
            LastPlayer = new FakeWavePlayer();
            LastSource = source;

            bool exclusive = target.Mode == EAudioOutputMode.Exclusive && FallbackReason is null;
            string deviceId = target.FollowsWindowsDefault ? "speakers" : target.PreferredDeviceId;

            return new AudioOutputHandle(LastPlayer, deviceId, true, exclusive ? EAudioOutputMode.Exclusive : EAudioOutputMode.Shared, target.Mode == EAudioOutputMode.Exclusive ? FallbackReason : null, exclusive ? ExclusiveFormat : null);
        }
    }

    private sealed class FakeWavePlayer : IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;

        public WaveFormat OutputWaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);

        public float Volume { get; set; } = 1f;

        public bool IsDisposed { get; private set; }

        public void Init(IWaveProvider waveProvider)
        {
        }

        public void Play() => PlaybackState = PlaybackState.Playing;

        public void Pause() => PlaybackState = PlaybackState.Paused;

        public void Stop() => PlaybackState = PlaybackState.Stopped;

        public void Dispose() => IsDisposed = true;

        public void RaiseStopped(Exception? exception) => PlaybackStopped?.Invoke(this, new StoppedEventArgs(exception));
    }
}