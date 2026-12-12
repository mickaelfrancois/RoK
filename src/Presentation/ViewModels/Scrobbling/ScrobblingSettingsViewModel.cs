using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Options;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Options;
using Rok.Domain.Enums;

namespace Rok.ViewModels.Scrobbling;

/// <summary>
/// Drives the scrobbling card of the options: Last.fm and ListenBrainz connection, disconnection and activation.
/// It holds no UI type and reads no resource, so it can be created and tested without a window.
/// </summary>
public partial class ScrobblingSettingsViewModel : ObservableObject
{
    private readonly ScrobbleAccountService _accounts;
    private readonly IAppOptions _options;
    private readonly IExternalUriLauncher _launcher;
    private readonly ISettingsFile _settingsFile;
    private readonly IScrobbleQueueFlusher _flusher;
    private readonly ILogger<ScrobblingSettingsViewModel> _logger;

    /// <summary>Initializes a new instance of the <see cref="ScrobblingSettingsViewModel"/> class.</summary>
    /// <param name="accounts">Account service.</param>
    /// <param name="options">Application options.</param>
    /// <param name="lastFmOptions">Last.fm application credentials.</param>
    /// <param name="launcher">Opens the Last.fm authorization page.</param>
    /// <param name="settingsFile">Settings file, saved after every change.</param>
    /// <param name="flusher">Queue flusher, asked to send when a service is switched on.</param>
    /// <param name="logger">Logger.</param>
    public ScrobblingSettingsViewModel(
        ScrobbleAccountService accounts,
        IAppOptions options,
        IOptions<LastFmOptions> lastFmOptions,
        IExternalUriLauncher launcher,
        ISettingsFile settingsFile,
        IScrobbleQueueFlusher flusher,
        ILogger<ScrobblingSettingsViewModel> logger)
    {
        _accounts = Guard.NotNull(accounts);
        _options = Guard.NotNull(options);
        _launcher = Guard.NotNull(launcher);
        _settingsFile = Guard.NotNull(settingsFile);
        _flusher = Guard.NotNull(flusher);
        _logger = Guard.NotNull(logger);

        IsLastFmAvailable = Guard.NotNull(lastFmOptions).Value.IsConfigured;
        Refresh();
    }

    /// <summary>Gets a value indicating whether the Last.fm application credentials are configured. The Last.fm part is hidden otherwise.</summary>
    public bool IsLastFmAvailable { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLastFmConnected), nameof(IsLastFmLinked), nameof(CanConnectLastFm), nameof(IsLastFmConnecting))]
    public partial EScrobbleConnectionState LastFmState { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListenBrainzConnected), nameof(IsListenBrainzLinked), nameof(CanConnectListenBrainz), nameof(IsListenBrainzConnecting))]
    public partial EScrobbleConnectionState ListenBrainzState { get; private set; }

    [ObservableProperty]
    public partial string? LastFmUserName { get; private set; }

    [ObservableProperty]
    public partial string? ListenBrainzUserName { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLastFmNotAuthorized), nameof(IsLastFmFailed))]
    public partial EScrobbleConnectionError LastFmError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListenBrainzInvalidToken), nameof(IsListenBrainzFailed))]
    public partial EScrobbleConnectionError ListenBrainzError { get; private set; }

    /// <summary>Gets a value indicating whether the browser was opened and the user must now finish the Last.fm connection.</summary>
    [ObservableProperty]
    public partial bool IsLastFmAwaitingAuthorization { get; private set; }

    public bool IsLastFmConnected => LastFmState == EScrobbleConnectionState.Connected;

    public bool LastFmReconnectRequired => LastFmState == EScrobbleConnectionState.ReconnectRequired;

    public bool IsLastFmConnecting => LastFmState == EScrobbleConnectionState.Connecting;

    /// <summary>Gets a value indicating whether an account is linked, working or not (the disconnect button is shown).</summary>
    public bool IsLastFmLinked => LastFmState is EScrobbleConnectionState.Connected or EScrobbleConnectionState.ReconnectRequired;

    public bool CanConnectLastFm => LastFmState is EScrobbleConnectionState.Disconnected or EScrobbleConnectionState.ReconnectRequired;

    public bool IsLastFmNotAuthorized => LastFmError == EScrobbleConnectionError.NotAuthorized;

    public bool IsLastFmFailed => LastFmError == EScrobbleConnectionError.Failed;

    public bool IsListenBrainzConnected => ListenBrainzState == EScrobbleConnectionState.Connected;

    public bool ListenBrainzReconnectRequired => ListenBrainzState == EScrobbleConnectionState.ReconnectRequired;

    public bool IsListenBrainzConnecting => ListenBrainzState == EScrobbleConnectionState.Connecting;

    public bool IsListenBrainzLinked => ListenBrainzState is EScrobbleConnectionState.Connected or EScrobbleConnectionState.ReconnectRequired;

    public bool CanConnectListenBrainz => ListenBrainzState is EScrobbleConnectionState.Disconnected or EScrobbleConnectionState.ReconnectRequired;

    public bool IsListenBrainzInvalidToken => ListenBrainzError == EScrobbleConnectionError.InvalidToken;

    public bool IsListenBrainzFailed => ListenBrainzError == EScrobbleConnectionError.Failed;

    /// <summary>Gets or sets whether Last.fm scrobbling is on. Saved at once; switching on asks for a send pass.</summary>
    public bool LastFmEnabled
    {
        get => _options.LastFmScrobblingEnabled;
        set
        {
            if (value == _options.LastFmScrobblingEnabled)
                return;

            _options.LastFmScrobblingEnabled = value;
            OnPropertyChanged();
            OnEnabledChanged(value);
        }
    }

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
        EScrobbleAccountState lastFm = _accounts.GetState(EScrobbleService.LastFm);

        LastFmState = IsLastFmAwaitingAuthorization && lastFm == EScrobbleAccountState.Disconnected
            ? EScrobbleConnectionState.Connecting
            : Map(lastFm);

        ListenBrainzState = ListenBrainzState == EScrobbleConnectionState.Connecting
            ? EScrobbleConnectionState.Connecting
            : Map(_accounts.GetState(EScrobbleService.ListenBrainz));

        LastFmUserName = _accounts.GetUserName(EScrobbleService.LastFm);
        ListenBrainzUserName = _accounts.GetUserName(EScrobbleService.ListenBrainz);
        OnPropertyChanged(nameof(LastFmEnabled));
        OnPropertyChanged(nameof(ListenBrainzEnabled));
    }

    [RelayCommand]
    private async Task ConnectLastFmAsync()
    {
        if (!IsLastFmAvailable || !CanConnectLastFm)
            return;

        LastFmError = EScrobbleConnectionError.None;
        LastFmState = EScrobbleConnectionState.Connecting;

        try
        {
            string? url = await _accounts.BeginLastFmAuthAsync(CancellationToken.None);

            if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || !await _launcher.LaunchAsync(uri))
            {
                FailLastFm(EScrobbleConnectionError.Failed);

                return;
            }

            IsLastFmAwaitingAuthorization = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Last.fm connection could not start");
            FailLastFm(EScrobbleConnectionError.Failed);
        }
    }

    [RelayCommand]
    private async Task CompleteLastFmAsync()
    {
        if (!IsLastFmAwaitingAuthorization)
            return;

        LastFmError = EScrobbleConnectionError.None;

        try
        {
            ELastFmSessionStatus status = await _accounts.CompleteLastFmAuthAsync(CancellationToken.None);

            switch (status)
            {
                case ELastFmSessionStatus.Connected:
                    IsLastFmAwaitingAuthorization = false;
                    Refresh();
                    await EnableAndSaveAsync(EScrobbleService.LastFm);
                    break;

                case ELastFmSessionStatus.Pending:
                    LastFmError = EScrobbleConnectionError.NotAuthorized;
                    break;

                default:
                    FailLastFm(EScrobbleConnectionError.Failed);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Last.fm connection could not be completed");
            FailLastFm(EScrobbleConnectionError.Failed);
        }
    }

    [RelayCommand]
    private void CancelLastFm()
    {
        if (!IsLastFmAwaitingAuthorization)
            return;

        FailLastFm(EScrobbleConnectionError.None);
    }

    [RelayCommand]
    private Task DisconnectLastFmAsync()
    {
        IsLastFmAwaitingAuthorization = false;
        LastFmError = EScrobbleConnectionError.None;
        return DisconnectAsync(EScrobbleService.LastFm);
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
                await EnableAndSaveAsync(EScrobbleService.ListenBrainz);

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
    private Task DisconnectListenBrainzAsync()
    {
        ListenBrainzError = EScrobbleConnectionError.None;
        return DisconnectAsync(EScrobbleService.ListenBrainz);
    }

    private async Task DisconnectAsync(EScrobbleService service)
    {
        bool disconnected = false;

        try
        {
            disconnected = await _accounts.DisconnectAsync(service, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scrobbling: {Service} could not be disconnected", service);
        }

        if (!disconnected)
        {
            if (service == EScrobbleService.LastFm)
                LastFmError = EScrobbleConnectionError.Failed;
            else
                ListenBrainzError = EScrobbleConnectionError.Failed;
        }

        Refresh();
        await SaveAsync();
    }

    private Task EnableAndSaveAsync(EScrobbleService service)
    {
        if (service == EScrobbleService.LastFm)
        {
            _options.LastFmScrobblingEnabled = true;
            OnPropertyChanged(nameof(LastFmEnabled));
        }
        else
        {
            _options.ListenBrainzScrobblingEnabled = true;
            OnPropertyChanged(nameof(ListenBrainzEnabled));
        }

        _flusher.RequestFlush();

        return SaveAsync();
    }

    private void FailLastFm(EScrobbleConnectionError error)
    {
        IsLastFmAwaitingAuthorization = false;
        LastFmError = error;
        Refresh();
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