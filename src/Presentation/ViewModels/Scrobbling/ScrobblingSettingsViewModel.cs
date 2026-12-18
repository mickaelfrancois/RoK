using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;

namespace Rok.ViewModels.Scrobbling;

/// <summary>
/// Drives the scrobbling card of the options: ListenBrainz connection, disconnection and activation.
/// It holds no UI type and reads no resource, so it can be created and tested without a window.
/// </summary>
public partial class ScrobblingSettingsViewModel : ObservableObject
{
    private readonly ScrobbleAccountService _accounts;
    private readonly IAppOptions _options;
    private readonly ISettingsFile _settingsFile;
    private readonly IScrobbleQueueFlusher _flusher;
    private readonly ITelemetryClient _telemetryClient;
    private readonly ILogger<ScrobblingSettingsViewModel> _logger;

    /// <summary>Initializes a new instance of the <see cref="ScrobblingSettingsViewModel"/> class.</summary>
    /// <param name="accounts">Account service.</param>
    /// <param name="options">Application options.</param>
    /// <param name="settingsFile">Settings file, saved after every change.</param>
    /// <param name="flusher">Queue flusher, asked to send when a service is switched on.</param>
    /// <param name="telemetryClient">Telemetry client, told when an account is connected.</param>
    /// <param name="logger">Logger.</param>
    public ScrobblingSettingsViewModel(
        ScrobbleAccountService accounts,
        IAppOptions options,
        ISettingsFile settingsFile,
        IScrobbleQueueFlusher flusher,
        ITelemetryClient telemetryClient,
        ILogger<ScrobblingSettingsViewModel> logger)
    {
        _accounts = Guard.NotNull(accounts);
        _options = Guard.NotNull(options);
        _settingsFile = Guard.NotNull(settingsFile);
        _flusher = Guard.NotNull(flusher);
        _telemetryClient = Guard.NotNull(telemetryClient);
        _logger = Guard.NotNull(logger);

        Refresh();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListenBrainzConnected), nameof(IsListenBrainzLinked), nameof(CanConnectListenBrainz), nameof(IsListenBrainzConnecting), nameof(ShowListenBrainzSignup))]
    public partial EScrobbleConnectionState ListenBrainzState { get; private set; }

    [ObservableProperty]
    public partial string? ListenBrainzUserName { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListenBrainzInvalidToken), nameof(IsListenBrainzFailed))]
    public partial EScrobbleConnectionError ListenBrainzError { get; private set; }

    public bool IsListenBrainzConnected => ListenBrainzState == EScrobbleConnectionState.Connected;

    public bool ListenBrainzReconnectRequired => ListenBrainzState == EScrobbleConnectionState.ReconnectRequired;

    public bool IsListenBrainzConnecting => ListenBrainzState == EScrobbleConnectionState.Connecting;

    /// <summary>Gets a value indicating whether an account is linked, working or not (the disconnect button is shown).</summary>
    public bool IsListenBrainzLinked => ListenBrainzState is EScrobbleConnectionState.Connected or EScrobbleConnectionState.ReconnectRequired;

    public bool CanConnectListenBrainz => ListenBrainzState is EScrobbleConnectionState.Disconnected or EScrobbleConnectionState.ReconnectRequired;

    /// <summary>Gets a value indicating whether the account creation link and presentation are shown (no working account).</summary>
    public bool ShowListenBrainzSignup => ListenBrainzState != EScrobbleConnectionState.Connected;

    public bool IsListenBrainzInvalidToken => ListenBrainzError == EScrobbleConnectionError.InvalidToken;

    public bool IsListenBrainzFailed => ListenBrainzError == EScrobbleConnectionError.Failed;

    /// <summary>Gets or sets whether ListenBrainz scrobbling is on. Saved at once; switching on asks for a send pass.</summary>
    public bool ListenBrainzEnabled
    {
        get => _options.ListenBrainzScrobblingEnabled;
        set
        {
            if (value == _options.ListenBrainzScrobblingEnabled)
                return;

            _options.ListenBrainzScrobblingEnabled = value;
            OnPropertyChanged();
            OnEnabledChanged(value);
        }
    }

    /// <summary>Reads the account states again. Call it on the UI thread when an account state message arrives.</summary>
    public void Refresh()
    {
        ListenBrainzState = ListenBrainzState == EScrobbleConnectionState.Connecting
            ? EScrobbleConnectionState.Connecting
            : Map(_accounts.GetState(EScrobbleService.ListenBrainz));

        ListenBrainzUserName = _accounts.GetUserName(EScrobbleService.ListenBrainz);
        OnPropertyChanged(nameof(ListenBrainzEnabled));
    }

    [RelayCommand]
    private async Task ConnectListenBrainzAsync(string? token)
    {
        if (!CanConnectListenBrainz || string.IsNullOrWhiteSpace(token))
            return;

        ListenBrainzError = EScrobbleConnectionError.None;
        ListenBrainzState = EScrobbleConnectionState.Connecting;

        try
        {
            if (await _accounts.ConnectListenBrainzAsync(token, CancellationToken.None))
            {
                ListenBrainzState = EScrobbleConnectionState.Disconnected;
                Refresh();
                await EnableAndSaveAsync();
                _ = _telemetryClient.CaptureEventAsync("Feature", "ListenBrainzConnected");

                return;
            }

            ListenBrainzError = EScrobbleConnectionError.InvalidToken;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ListenBrainz token could not be checked");
            ListenBrainzError = EScrobbleConnectionError.Failed;
        }

        ListenBrainzState = EScrobbleConnectionState.Disconnected;
        Refresh();
    }

    [RelayCommand]
    private async Task DisconnectListenBrainzAsync()
    {
        ListenBrainzError = EScrobbleConnectionError.None;
        bool disconnected = false;

        try
        {
            disconnected = await _accounts.DisconnectAsync(EScrobbleService.ListenBrainz, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scrobbling: {Service} could not be disconnected", EScrobbleService.ListenBrainz);
        }

        if (!disconnected)
            ListenBrainzError = EScrobbleConnectionError.Failed;

        Refresh();
        await SaveAsync();
    }

    private Task EnableAndSaveAsync()
    {
        _options.ListenBrainzScrobblingEnabled = true;
        OnPropertyChanged(nameof(ListenBrainzEnabled));
        _flusher.RequestFlush();

        return SaveAsync();
    }

    private void OnEnabledChanged(bool enabled)
    {
        if (enabled)
            _flusher.RequestFlush();

        _ = SaveAsync();
    }

    private async Task SaveAsync()
    {
        try
        {
            await _settingsFile.SaveAsync(_options);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scrobbling settings could not be saved");
        }
    }

    private static EScrobbleConnectionState Map(EScrobbleAccountState state) => state switch
    {
        EScrobbleAccountState.Connected => EScrobbleConnectionState.Connected,
        EScrobbleAccountState.ReconnectRequired => EScrobbleConnectionState.ReconnectRequired,
        _ => EScrobbleConnectionState.Disconnected,
    };
}