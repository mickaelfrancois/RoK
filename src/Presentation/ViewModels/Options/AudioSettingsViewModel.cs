using CommunityToolkit.Mvvm.ComponentModel;
using Rok.Application.Player;
using Rok.Application.Player.Output;

namespace Rok.ViewModels.Options;

/// <summary>Severity of the audio output status line.</summary>
public enum EOutputStatusSeverity
{
    Informational,
    Warning
}

/// <summary>An output device offered in the list; an empty identifier follows the Windows default device.</summary>
/// <param name="Id">Device identifier.</param>
/// <param name="Name">Name shown.</param>
public sealed record OutputDeviceItem(string Id, string Name);

/// <summary>
/// Drives the playback and audio output sections of the options. They share one view model because the crossfade is
/// unavailable in exclusive output mode. It reads its texts through <see cref="IStringResourceProvider"/> and holds
/// no UI type, so it can be created and tested without a window.
/// </summary>
public partial class AudioSettingsViewModel : ObservableObject
{
    private readonly IAppOptions _options;
    private readonly IMessenger _messenger;
    private readonly IStringResourceProvider _resources;
    private readonly IAudioDeviceService _audioDeviceService;
    private readonly IPlayerEngine _playerEngine;
    private readonly ILogger<AudioSettingsViewModel> _logger;
    private bool _isLoadingDevices;

    public AudioSettingsViewModel(
        IAppOptions options,
        IMessenger messenger,
        IStringResourceProvider resources,
        IAudioDeviceService audioDeviceService,
        IPlayerEngine playerEngine,
        ILogger<AudioSettingsViewModel> logger)
    {
        _options = Guard.NotNull(options);
        _messenger = Guard.NotNull(messenger);
        _resources = Guard.NotNull(resources);
        _audioDeviceService = Guard.NotNull(audioDeviceService);
        _playerEngine = Guard.NotNull(playerEngine);
        _logger = Guard.NotNull(logger);
    }

    public ObservableCollection<OutputDeviceItem> OutputDevices { get; } = [];

    [ObservableProperty]
    public partial string OutputStatusText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial EOutputStatusSeverity OutputStatusSeverity { get; private set; }

    public double CrossfadeDurationMin => CrossfadeDuration.MinSeconds;

    public double CrossfadeDurationMax => CrossfadeDuration.MaxSeconds;

    public double ReplayGainPreampMin => ReplayGainCalculator.MinPreampDb;

    public double ReplayGainPreampMax => ReplayGainCalculator.MaxPreampDb;

    public double ReplayGainPreampStep => ReplayGainCalculator.PreampStepDb;

    public bool CrossFade
    {
        get => _options.CrossFade;
        set
        {
            if (_options.CrossFade == value)
                return;

            _options.CrossFade = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCrossfadeDurationEnabled));
            OnPropertyChanged(nameof(IsMixEnabled));
        }
    }

    public double CrossfadeDurationSeconds
    {
        get => CrossfadeDuration.Clamp(_options.CrossfadeDurationSeconds);
        set
        {
            if (double.IsNaN(value))
                return;

            int seconds = CrossfadeDuration.Clamp((int)Math.Round(value));

            if (_options.CrossfadeDurationSeconds == seconds)
                return;

            _options.CrossfadeDurationSeconds = seconds;
            OnPropertyChanged();
        }
    }

    public bool MixMode
    {
        get => _options.MixMode;
        set
        {
            if (_options.MixMode == value)
                return;

            _options.MixMode = value;
            OnPropertyChanged();
        }
    }

    public bool PauseOnCall
    {
        get => _options.PauseOnCall;
        set
        {
            if (_options.PauseOnCall == value)
                return;

            _options.PauseOnCall = value;
            OnPropertyChanged();
        }
    }

    public string ReplayGainModeString
    {
        get => _options.ReplayGainMode.ToString();
        set
        {
            if (!Enum.TryParse(value, out EReplayGainMode mode) || mode == _options.ReplayGainMode)
                return;

            _options.ReplayGainMode = mode;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsPreampEnabled));
            _messenger.Send(new ReplayGainOptionsChanged());
        }
    }

    public double ReplayGainPreampDb
    {
        get => _options.ReplayGainPreampDb;
        set
        {
            if (double.IsNaN(value))
                return;

            double preamp = Math.Clamp(value, ReplayGainCalculator.MinPreampDb, ReplayGainCalculator.MaxPreampDb);

            if (preamp.Equals(_options.ReplayGainPreampDb))
                return;

            _options.ReplayGainPreampDb = preamp;
            OnPropertyChanged();
            _messenger.Send(new ReplayGainOptionsChanged());
        }
    }

    public string OutputModeString
    {
        get => _options.OutputMode.ToString();
        set
        {
            if (!Enum.TryParse(value, out EAudioOutputMode mode) || mode == _options.OutputMode)
                return;

            _options.OutputMode = mode;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCrossfadeAvailable));
            OnPropertyChanged(nameof(IsCrossfadeDurationEnabled));
            OnPropertyChanged(nameof(IsMixEnabled));
            OnPropertyChanged(nameof(ShowExclusiveCrossfadeNotice));
            _messenger.Send(new AudioOutputOptionsChanged());
        }
    }

    /// <summary>Gets a value indicating whether the crossfade can be used: it cannot in exclusive output mode.</summary>
    public bool IsCrossfadeAvailable => _options.OutputMode != EAudioOutputMode.Exclusive;

    public bool IsCrossfadeDurationEnabled => IsCrossfadeAvailable && _options.CrossFade;

    public bool IsMixEnabled => IsCrossfadeAvailable && _options.CrossFade;

    /// <summary>Gets a value indicating whether the sentence pointing to the audio output section is shown.</summary>
    public bool ShowExclusiveCrossfadeNotice => !IsCrossfadeAvailable;

    /// <summary>Gets a value indicating whether the preamp can be used: only while the normalization is on.</summary>
    public bool IsPreampEnabled => _options.ReplayGainMode != EReplayGainMode.Off;

    /// <summary>Gets or sets the chosen output device; changing it applies the choice at once.</summary>
    public OutputDeviceItem? SelectedOutputDevice
    {
        get => OutputDevices.FirstOrDefault(device => device.Id == (_options.OutputDeviceId ?? string.Empty));
        set
        {
            if (_isLoadingDevices || value is null || value.Id == (_options.OutputDeviceId ?? string.Empty))
                return;

            _options.OutputDeviceId = value.Id;
            OnPropertyChanged();
            _messenger.Send(new AudioOutputOptionsChanged());
        }
    }

    /// <summary>
    /// Lists the Windows default device first, then the active devices. A chosen device that is unplugged stays listed as
    /// disconnected, so opening the options never replaces the saved choice.
    /// </summary>
    public void LoadOutputDevices()
    {
        List<OutputDeviceItem> items = [new(string.Empty, _resources.GetString("OptionsOutputDeviceDefault"))];

        try
        {
            items.AddRange(_audioDeviceService.GetSnapshot().Active.Select(device => new OutputDeviceItem(device.Id, device.Name)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to list the audio output devices");
        }

        string savedId = _options.OutputDeviceId ?? string.Empty;

        if (!items.Exists(item => item.Id == savedId))
            items.Add(new OutputDeviceItem(savedId, _resources.GetString("OptionsOutputDeviceDisconnected")));

        _isLoadingDevices = true;

        OutputDevices.Clear();

        foreach (OutputDeviceItem item in items)
            OutputDevices.Add(item);

        _isLoadingDevices = false;

        OnPropertyChanged(nameof(SelectedOutputDevice));
    }

    /// <summary>Shows the status of the output as the player engine reports it now.</summary>
    public void RefreshOutputStatus() => ShowOutputStatus(_playerEngine.OutputState, _playerEngine.IsLive);

    /// <summary>Shows the status of the output.</summary>
    /// <param name="state">The actual state of the output.</param>
    /// <param name="isLive">Whether a live stream is playing.</param>
    public void ShowOutputStatus(AudioOutputState state, bool isLive)
    {
        EAudioOutputStatus status = AudioOutputStatusResolver.Resolve(state, isLive);
        string text = _resources.GetString(AudioOutputTextKeys.Status(status));

        if (status == EAudioOutputStatus.SharedFallback && state.FallbackReason is EExclusiveFallbackReason reason)
            text += Environment.NewLine + _resources.GetString(AudioOutputTextKeys.FallbackToolTip(reason));

        OutputStatusText = text;
        OutputStatusSeverity = status == EAudioOutputStatus.SharedFallback ? EOutputStatusSeverity.Warning : EOutputStatusSeverity.Informational;
    }
}