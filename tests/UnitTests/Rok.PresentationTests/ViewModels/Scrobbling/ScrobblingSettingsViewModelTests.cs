using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Options;
using Rok.Domain.Enums;
using Rok.Services;
using Rok.ViewModels.Scrobbling;

namespace Rok.PresentationTests.ViewModels.Scrobbling;

public class ScrobblingSettingsViewModelTests
{
    private readonly Mock<IScrobbleCredentialStore> _credentials = new();
    private readonly Mock<ILastFmAuthClient> _lastFmAuth = new();
    private readonly Mock<IListenBrainzAuthClient> _listenBrainzAuth = new();
    private readonly Mock<IScrobbleQueueRepository> _queue = new();
    private readonly Mock<IExternalUriLauncher> _launcher = new();
    private readonly Mock<ISettingsFile> _settingsFile = new();
    private readonly Mock<IScrobbleQueueFlusher> _flusher = new();
    private readonly AppOptions _options = new();

    public ScrobblingSettingsViewModelTests()
    {
        _credentials.Setup(c => c.Remove(It.IsAny<EScrobbleService>())).Returns(true);
    }

    private ScrobblingSettingsViewModel CreateSut(bool lastFmConfigured = true)
    {
        ScrobbleAccountService accounts = new(
            _credentials.Object,
            _options,
            _lastFmAuth.Object,
            _listenBrainzAuth.Object,
            _queue.Object,
            new Messenger(),
            NullLogger<ScrobbleAccountService>.Instance);

        LastFmOptions lastFmOptions = lastFmConfigured
            ? new LastFmOptions { ApiKey = "key", ApiSecret = "secret" }
            : new LastFmOptions();

        return new ScrobblingSettingsViewModel(
            accounts,
            _options,
            new OptionsWrapper<LastFmOptions>(lastFmOptions),
            _launcher.Object,
            _settingsFile.Object,
            _flusher.Object,
            NullLogger<ScrobblingSettingsViewModel>.Instance);
    }

    [Fact(DisplayName = "connect_listenbrainz_with_valid_token_connects_and_enables_scrobbling")]
    public async Task ConnectListenBrainz_ValidToken_ConnectsAndEnables()
    {
        // Arrange
        _listenBrainzAuth.Setup(c => c.ValidateTokenAsync("tok", It.IsAny<CancellationToken>())).ReturnsAsync("alice");
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        await sut.ConnectListenBrainzCommand.ExecuteAsync("tok");

        // Assert
        Assert.Equal(EScrobbleConnectionState.Connected, sut.ListenBrainzState);
        Assert.Equal("alice", sut.ListenBrainzUserName);
        Assert.True(sut.ListenBrainzEnabled);
        Assert.True(_options.ListenBrainzScrobblingEnabled);
        Assert.Equal(EScrobbleConnectionError.None, sut.ListenBrainzError);
        _credentials.Verify(c => c.Set(EScrobbleService.ListenBrainz, "alice", "tok"), Times.Once);
        _settingsFile.Verify(s => s.SaveAsync(_options), Times.Once);
        _flusher.Verify(f => f.RequestFlush(), Times.Once);
    }

    [Fact(DisplayName = "complete_lastfm_saves_the_settings_only_once")]
    public async Task CompleteLastFm_Authorized_SavesOnce()
    {
        // Arrange
        SetupLastFmAuthorization();
        _lastFmAuth.Setup(c => c.GetSessionAsync("t1", It.IsAny<CancellationToken>())).ReturnsAsync(LastFmSessionResult.Connected("sk", "bob"));
        ScrobblingSettingsViewModel sut = CreateSut();
        await sut.ConnectLastFmCommand.ExecuteAsync(null);

        // Act
        await sut.CompleteLastFmCommand.ExecuteAsync(null);

        // Assert
        _settingsFile.Verify(s => s.SaveAsync(_options), Times.Once);
    }

    [Fact(DisplayName = "disconnect_listenbrainz_reports_failure_and_stays_linked_when_the_secret_cannot_be_removed")]
    public async Task DisconnectListenBrainz_RemoveFails_ReportsFailure()
    {
        // Arrange
        _listenBrainzAuth.Setup(c => c.ValidateTokenAsync("tok", It.IsAny<CancellationToken>())).ReturnsAsync("alice");
        ScrobblingSettingsViewModel sut = CreateSut();
        await sut.ConnectListenBrainzCommand.ExecuteAsync("tok");
        _credentials.Setup(c => c.Remove(EScrobbleService.ListenBrainz)).Returns(false);

        // Act
        await sut.DisconnectListenBrainzCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.IsListenBrainzFailed);
        Assert.Equal(EScrobbleConnectionState.Connected, sut.ListenBrainzState);
        Assert.Equal("alice", sut.ListenBrainzUserName);
    }

    [Fact(DisplayName = "connect_listenbrainz_with_invalid_token_keeps_disconnected_and_stores_nothing")]
    public async Task ConnectListenBrainz_InvalidToken_StaysDisconnected()
    {
        // Arrange
        _listenBrainzAuth.Setup(c => c.ValidateTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        await sut.ConnectListenBrainzCommand.ExecuteAsync("bad");

        // Assert
        Assert.Equal(EScrobbleConnectionState.Disconnected, sut.ListenBrainzState);
        Assert.Equal(EScrobbleConnectionError.InvalidToken, sut.ListenBrainzError);
        Assert.True(sut.IsListenBrainzInvalidToken);
        Assert.False(_options.ListenBrainzScrobblingEnabled);
        _credentials.Verify(c => c.Set(It.IsAny<EScrobbleService>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact(DisplayName = "connect_listenbrainz_with_empty_token_does_nothing")]
    public async Task ConnectListenBrainz_EmptyToken_DoesNothing()
    {
        // Arrange
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        await sut.ConnectListenBrainzCommand.ExecuteAsync("  ");

        // Assert
        _listenBrainzAuth.Verify(c => c.ValidateTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(EScrobbleConnectionState.Disconnected, sut.ListenBrainzState);
    }

    [Fact(DisplayName = "disconnect_listenbrainz_removes_secret_and_returns_to_disconnected")]
    public async Task DisconnectListenBrainz_RemovesSecret()
    {
        // Arrange
        _listenBrainzAuth.Setup(c => c.ValidateTokenAsync("tok", It.IsAny<CancellationToken>())).ReturnsAsync("alice");
        ScrobblingSettingsViewModel sut = CreateSut();
        await sut.ConnectListenBrainzCommand.ExecuteAsync("tok");

        // Act
        await sut.DisconnectListenBrainzCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(EScrobbleConnectionState.Disconnected, sut.ListenBrainzState);
        Assert.Null(sut.ListenBrainzUserName);
        _credentials.Verify(c => c.Remove(EScrobbleService.ListenBrainz), Times.Once);
        _queue.Verify(q => q.PurgeAsync(EScrobbleService.ListenBrainz, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "lastfm_is_unavailable_and_cannot_connect_when_not_configured")]
    public async Task ConnectLastFm_NotConfigured_DoesNothing()
    {
        // Arrange
        ScrobblingSettingsViewModel sut = CreateSut(lastFmConfigured: false);

        // Act
        await sut.ConnectLastFmCommand.ExecuteAsync(null);

        // Assert
        Assert.False(sut.IsLastFmAvailable);
        _lastFmAuth.Verify(c => c.GetTokenAsync(It.IsAny<CancellationToken>()), Times.Never);
        _launcher.Verify(l => l.LaunchAsync(It.IsAny<Uri>()), Times.Never);
    }

    [Fact(DisplayName = "connect_lastfm_opens_browser_then_waits_for_user")]
    public async Task ConnectLastFm_OpensBrowser_AndWaits()
    {
        // Arrange
        SetupLastFmAuthorization();
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        await sut.ConnectLastFmCommand.ExecuteAsync(null);

        // Assert
        _launcher.Verify(l => l.LaunchAsync(new Uri("https://www.last.fm/api/auth/?api_key=key&token=t1")), Times.Once);
        Assert.True(sut.IsLastFmAwaitingAuthorization);
        Assert.Equal(EScrobbleConnectionState.Connecting, sut.LastFmState);
    }

    [Fact(DisplayName = "complete_lastfm_while_pending_reports_not_authorized_and_keeps_waiting")]
    public async Task CompleteLastFm_Pending_KeepsWaiting()
    {
        // Arrange
        SetupLastFmAuthorization();
        _lastFmAuth.Setup(c => c.GetSessionAsync("t1", It.IsAny<CancellationToken>())).ReturnsAsync(LastFmSessionResult.Pending);
        ScrobblingSettingsViewModel sut = CreateSut();
        await sut.ConnectLastFmCommand.ExecuteAsync(null);

        // Act
        await sut.CompleteLastFmCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.IsLastFmNotAuthorized);
        Assert.True(sut.IsLastFmAwaitingAuthorization);
        Assert.Equal(EScrobbleConnectionState.Connecting, sut.LastFmState);
    }

    [Fact(DisplayName = "complete_lastfm_when_authorized_connects_and_enables_scrobbling")]
    public async Task CompleteLastFm_Authorized_Connects()
    {
        // Arrange
        SetupLastFmAuthorization();
        _lastFmAuth.Setup(c => c.GetSessionAsync("t1", It.IsAny<CancellationToken>())).ReturnsAsync(LastFmSessionResult.Connected("sk", "bob"));
        ScrobblingSettingsViewModel sut = CreateSut();
        await sut.ConnectLastFmCommand.ExecuteAsync(null);

        // Act
        await sut.CompleteLastFmCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(EScrobbleConnectionState.Connected, sut.LastFmState);
        Assert.Equal("bob", sut.LastFmUserName);
        Assert.False(sut.IsLastFmAwaitingAuthorization);
        Assert.True(_options.LastFmScrobblingEnabled);
        _credentials.Verify(c => c.Set(EScrobbleService.LastFm, "bob", "sk"), Times.Once);
    }

    [Fact(DisplayName = "connect_lastfm_reports_failure_when_browser_cannot_open")]
    public async Task ConnectLastFm_BrowserFails_ReportsFailure()
    {
        // Arrange
        SetupLastFmAuthorization(launched: false);
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        await sut.ConnectLastFmCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.IsLastFmFailed);
        Assert.False(sut.IsLastFmAwaitingAuthorization);
        Assert.Equal(EScrobbleConnectionState.Disconnected, sut.LastFmState);
    }

    [Fact(DisplayName = "switching_scrobbling_on_saves_options_and_requests_a_flush")]
    public void LastFmEnabled_SwitchedOn_SavesAndRequestsFlush()
    {
        // Arrange
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        sut.ListenBrainzEnabled = true;

        // Assert
        Assert.True(_options.ListenBrainzScrobblingEnabled);
        _flusher.Verify(f => f.RequestFlush(), Times.Once);
        _settingsFile.Verify(s => s.SaveAsync(_options), Times.Once);
    }

    [Fact(DisplayName = "switching_scrobbling_off_saves_options_without_flush")]
    public void LastFmEnabled_SwitchedOff_SavesWithoutFlush()
    {
        // Arrange
        _options.LastFmScrobblingEnabled = true;
        ScrobblingSettingsViewModel sut = CreateSut();

        // Act
        sut.LastFmEnabled = false;

        // Assert
        Assert.False(_options.LastFmScrobblingEnabled);
        _flusher.Verify(f => f.RequestFlush(), Times.Never);
        _settingsFile.Verify(s => s.SaveAsync(_options), Times.Once);
    }

    [Fact(DisplayName = "refresh_shows_reconnect_required_after_credentials_are_rejected")]
    public void Refresh_ReconnectRequired_IsExposed()
    {
        // Arrange
        _credentials.Setup(c => c.Get(EScrobbleService.ListenBrainz)).Returns("secret");
        ScrobbleAccountService accounts = new(
            _credentials.Object,
            _options,
            _lastFmAuth.Object,
            _listenBrainzAuth.Object,
            _queue.Object,
            new Messenger(),
            NullLogger<ScrobbleAccountService>.Instance);
        ScrobblingSettingsViewModel sut = new(
            accounts,
            _options,
            new OptionsWrapper<LastFmOptions>(new LastFmOptions()),
            _launcher.Object,
            _settingsFile.Object,
            _flusher.Object,
            NullLogger<ScrobblingSettingsViewModel>.Instance);

        // Act
        accounts.MarkReconnectRequired(EScrobbleService.ListenBrainz);
        sut.Refresh();

        // Assert
        Assert.Equal(EScrobbleConnectionState.ReconnectRequired, sut.ListenBrainzState);
        Assert.True(sut.ListenBrainzReconnectRequired);
        Assert.True(sut.CanConnectListenBrainz);
        Assert.True(sut.IsListenBrainzLinked);
    }

    private void SetupLastFmAuthorization(bool launched = true)
    {
        _lastFmAuth.Setup(c => c.GetTokenAsync(It.IsAny<CancellationToken>())).ReturnsAsync("t1");
        _lastFmAuth.Setup(c => c.GetAuthorizeUrl("t1")).Returns("https://www.last.fm/api/auth/?api_key=key&token=t1");
        _launcher.Setup(l => l.LaunchAsync(It.IsAny<Uri>())).ReturnsAsync(launched);
    }
}