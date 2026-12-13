using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Interfaces;
using Rok.Application.Messages;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Application.Player.Output;
using Rok.Services;
using Rok.ViewModels.Options;

namespace Rok.PresentationTests.ViewModels.Options;

public class AudioSettingsViewModelTests
{
    private readonly AppOptions _options = new();
    private readonly Mock<IMessenger> _messenger = new();
    private readonly Mock<IStringResourceProvider> _resources = new();
    private readonly Mock<IAudioDeviceService> _devices = new();
    private readonly Mock<IPlayerEngine> _engine = new();

    public AudioSettingsViewModelTests()
    {
        _resources.Setup(r => r.GetString(It.IsAny<string>())).Returns<string>(key => key);
        _devices.Setup(d => d.GetSnapshot()).Returns(AudioDeviceSnapshot.Empty);
    }

    private AudioSettingsViewModel CreateSut() => new(
        _options,
        _messenger.Object,
        _resources.Object,
        _devices.Object,
        _engine.Object,
        NullLogger<AudioSettingsViewModel>.Instance);

    [Fact(DisplayName = "crossfade_is_disabled_in_exclusive_mode")]
    public void OutputMode_Exclusive_DisablesCrossfade()
    {
        // Arrange
        _options.CrossFade = true;
        AudioSettingsViewModel sut = CreateSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.OutputModeString = nameof(EAudioOutputMode.Exclusive);

        // Assert
        Assert.False(sut.IsCrossfadeAvailable);
        Assert.False(sut.IsCrossfadeDurationEnabled);
        Assert.False(sut.IsMixEnabled);
        Assert.True(sut.ShowExclusiveCrossfadeNotice);
        Assert.Contains(nameof(AudioSettingsViewModel.IsCrossfadeAvailable), changed);
        Assert.Contains(nameof(AudioSettingsViewModel.IsCrossfadeDurationEnabled), changed);
        Assert.Contains(nameof(AudioSettingsViewModel.IsMixEnabled), changed);
    }

    [Fact(DisplayName = "crossfade_is_enabled_again_in_shared_mode")]
    public void OutputMode_BackToShared_EnablesCrossfade()
    {
        // Arrange
        _options.CrossFade = true;
        _options.OutputMode = EAudioOutputMode.Exclusive;
        AudioSettingsViewModel sut = CreateSut();

        // Act
        sut.OutputModeString = nameof(EAudioOutputMode.Shared);

        // Assert
        Assert.True(sut.IsCrossfadeAvailable);
        Assert.True(sut.IsCrossfadeDurationEnabled);
        Assert.True(sut.IsMixEnabled);
        Assert.False(sut.ShowExclusiveCrossfadeNotice);
    }

    [Fact(DisplayName = "crossfade_duration_disabled_when_crossfade_off")]
    public void CrossFade_Off_DisablesDurationAndMix()
    {
        // Arrange
        _options.CrossFade = true;
        AudioSettingsViewModel sut = CreateSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.CrossFade = false;

        // Assert
        Assert.False(sut.IsCrossfadeDurationEnabled);
        Assert.False(sut.IsMixEnabled);
        Assert.Contains(nameof(AudioSettingsViewModel.IsCrossfadeDurationEnabled), changed);
    }

    [Fact(DisplayName = "preamp_disabled_when_normalization_off")]
    public void ReplayGainMode_Off_DisablesPreamp()
    {
        // Arrange
        _options.ReplayGainMode = EReplayGainMode.Track;
        AudioSettingsViewModel sut = CreateSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.ReplayGainModeString = nameof(EReplayGainMode.Off);

        // Assert
        Assert.False(sut.IsPreampEnabled);
        Assert.Contains(nameof(AudioSettingsViewModel.IsPreampEnabled), changed);
    }

    [Fact(DisplayName = "preamp_enabled_when_normalization_on")]
    public void ReplayGainMode_Track_EnablesPreamp()
    {
        // Arrange
        _options.ReplayGainMode = EReplayGainMode.Off;
        AudioSettingsViewModel sut = CreateSut();

        // Act
        sut.ReplayGainModeString = nameof(EReplayGainMode.Track);

        // Assert
        Assert.True(sut.IsPreampEnabled);
    }

    [Fact(DisplayName = "output_mode_change_sends_audio_output_options_changed")]
    public void OutputMode_Changed_SendsMessageOnce()
    {
        // Arrange
        AudioSettingsViewModel sut = CreateSut();

        // Act
        sut.OutputModeString = nameof(EAudioOutputMode.Exclusive);
        sut.OutputModeString = nameof(EAudioOutputMode.Exclusive);

        // Assert
        _messenger.Verify(m => m.Send(It.IsAny<AudioOutputOptionsChanged>()), Times.Once);
    }

    [Fact(DisplayName = "replay_gain_change_sends_message")]
    public void ReplayGainMode_Changed_SendsMessageOnce()
    {
        // Arrange
        _options.ReplayGainMode = EReplayGainMode.Off;
        AudioSettingsViewModel sut = CreateSut();

        // Act
        sut.ReplayGainModeString = nameof(EReplayGainMode.Album);
        sut.ReplayGainModeString = nameof(EReplayGainMode.Album);

        // Assert
        _messenger.Verify(m => m.Send(It.IsAny<ReplayGainOptionsChanged>()), Times.Once);
    }

    [Fact(DisplayName = "output_status_shared_fallback_is_a_warning")]
    public void ShowOutputStatus_SharedFallback_IsWarningWithReason()
    {
        // Arrange
        AudioSettingsViewModel sut = CreateSut();
        AudioOutputState state = new(true, "dac", true, EAudioOutputMode.Shared, EExclusiveFallbackReason.DeviceBusy, true);

        // Act
        sut.ShowOutputStatus(state, false);

        // Assert
        Assert.Equal(EOutputStatusSeverity.Warning, sut.OutputStatusSeverity);
        Assert.Contains(AudioOutputTextKeys.Status(EAudioOutputStatus.SharedFallback), sut.OutputStatusText);
        Assert.Contains(AudioOutputTextKeys.FallbackToolTip(EExclusiveFallbackReason.DeviceBusy), sut.OutputStatusText);
    }

    [Fact(DisplayName = "output_status_normal_is_informational")]
    public void ShowOutputStatus_Shared_IsInformational()
    {
        // Arrange
        AudioSettingsViewModel sut = CreateSut();
        AudioOutputState state = new(true, "dac", true, EAudioOutputMode.Shared, null, true);

        // Act
        sut.ShowOutputStatus(state, false);

        // Assert
        Assert.Equal(EOutputStatusSeverity.Informational, sut.OutputStatusSeverity);
        Assert.Equal(AudioOutputTextKeys.Status(EAudioOutputStatus.Shared), sut.OutputStatusText);
    }

    [Fact(DisplayName = "unplugged_chosen_device_stays_listed_as_disconnected")]
    public void LoadOutputDevices_SavedDeviceMissing_IsKeptAsDisconnected()
    {
        // Arrange
        _options.OutputDeviceId = "gone";
        AudioSettingsViewModel sut = CreateSut();

        // Act
        sut.LoadOutputDevices();

        // Assert
        Assert.Equal(2, sut.OutputDevices.Count);
        Assert.Equal("gone", sut.SelectedOutputDevice?.Id);
        Assert.Equal("OptionsOutputDeviceDisconnected", sut.SelectedOutputDevice?.Name);
    }
}