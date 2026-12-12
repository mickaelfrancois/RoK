using Moq;
using Rok.Application.Features.Scrobbling;
using Rok.Application.Messages;
using Rok.Domain.Enums;

namespace Rok.ApplicationTests.Features.Scrobbling;

public class ScrobbleAccountServiceTests
{
    private readonly ScrobbleTestSupport _support = new();

    [Fact(DisplayName = "disconnect_removes_the_secret_clears_the_name_and_purges_the_queue")]
    public async Task DisconnectAsync_RemovesSecretNameAndQueue()
    {
        // Arrange
        _support.Options.Object.ListenBrainzUserName = "alice";
        ScrobbleAccountService sut = _support.BuildAccounts();
        var states = new List<ScrobbleAccountStateChanged>();
        using IDisposable subscription = _support.Messenger.Subscribe<ScrobbleAccountStateChanged>(states.Add);

        // Act
        await sut.DisconnectAsync(EScrobbleService.ListenBrainz, CancellationToken.None);

        // Assert
        _support.Credentials.Verify(c => c.Remove(EScrobbleService.ListenBrainz), Times.Once);
        Assert.Null(_support.Options.Object.ListenBrainzUserName);
        _support.Queue.Verify(q => q.PurgeAsync(EScrobbleService.ListenBrainz, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(EScrobbleAccountState.Disconnected, sut.GetState(EScrobbleService.ListenBrainz));
        Assert.Equal(new ScrobbleAccountStateChanged(EScrobbleService.ListenBrainz, EScrobbleAccountState.Disconnected), Assert.Single(states));
    }

    [Fact(DisplayName = "disconnect_changes_nothing_when_the_secret_cannot_be_removed")]
    public async Task DisconnectAsync_RemoveFails_KeepsStateNameAndQueue()
    {
        // Arrange
        _support.Options.Object.ListenBrainzUserName = "alice";
        _support.Credentials.Setup(c => c.Remove(EScrobbleService.ListenBrainz)).Returns(false);
        ScrobbleAccountService sut = _support.BuildAccounts();

        // Act
        bool disconnected = await sut.DisconnectAsync(EScrobbleService.ListenBrainz, CancellationToken.None);

        // Assert
        Assert.False(disconnected);
        Assert.Equal("alice", _support.Options.Object.ListenBrainzUserName);
        Assert.Equal(EScrobbleAccountState.Connected, sut.GetState(EScrobbleService.ListenBrainz));
        _support.Queue.Verify(q => q.PurgeAsync(It.IsAny<EScrobbleService>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "reconnecting_listenbrainz_with_another_account_purges_the_previous_queue")]
    public async Task ConnectListenBrainzAsync_OtherAccount_PurgesQueue()
    {
        // Arrange
        _support.Options.Object.ListenBrainzUserName = "alice";
        _support.ListenBrainzAuth.Setup(a => a.ValidateTokenAsync("good", It.IsAny<CancellationToken>())).ReturnsAsync("carol");
        ScrobbleAccountService sut = _support.BuildAccounts();

        // Act
        await sut.ConnectListenBrainzAsync("good", CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.PurgeAsync(EScrobbleService.ListenBrainz, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "reconnecting_listenbrainz_with_the_same_account_keeps_the_queue")]
    public async Task ConnectListenBrainzAsync_SameAccount_KeepsQueue()
    {
        // Arrange
        _support.Options.Object.ListenBrainzUserName = "Alice";
        _support.ListenBrainzAuth.Setup(a => a.ValidateTokenAsync("good", It.IsAny<CancellationToken>())).ReturnsAsync("alice");
        ScrobbleAccountService sut = _support.BuildAccounts();

        // Act
        await sut.ConnectListenBrainzAsync("good", CancellationToken.None);

        // Assert
        _support.Queue.Verify(q => q.PurgeAsync(It.IsAny<EScrobbleService>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "invalid_listenbrainz_token_writes_nothing")]
    public async Task ConnectListenBrainzAsync_InvalidToken_WritesNothing()
    {
        // Arrange
        _support.ListenBrainzAuth.Setup(a => a.ValidateTokenAsync("bad", It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        ScrobbleAccountService sut = _support.BuildAccounts();

        // Act
        bool connected = await sut.ConnectListenBrainzAsync("bad", CancellationToken.None);

        // Assert
        Assert.False(connected);
        _support.Credentials.Verify(c => c.Set(It.IsAny<EScrobbleService>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        Assert.Null(_support.Options.Object.ListenBrainzUserName);
    }

    [Fact(DisplayName = "valid_listenbrainz_token_is_stored_with_the_user_name")]
    public async Task ConnectListenBrainzAsync_ValidToken_StoresSecretAndName()
    {
        // Arrange
        _support.ListenBrainzAuth.Setup(a => a.ValidateTokenAsync("good", It.IsAny<CancellationToken>())).ReturnsAsync("alice");
        ScrobbleAccountService sut = _support.BuildAccounts();

        // Act
        bool connected = await sut.ConnectListenBrainzAsync("  good ", CancellationToken.None);

        // Assert
        Assert.True(connected);
        _support.Credentials.Verify(c => c.Set(EScrobbleService.ListenBrainz, "alice", "good"), Times.Once);
        Assert.Equal("alice", _support.Options.Object.ListenBrainzUserName);
        Assert.Equal(EScrobbleAccountState.Connected, sut.GetState(EScrobbleService.ListenBrainz));
    }

    [Fact(DisplayName = "state_is_disconnected_without_a_stored_secret")]
    public void GetState_NoSecret_IsDisconnected()
    {
        // Arrange
        _support.Credentials.Setup(c => c.Get(EScrobbleService.ListenBrainz)).Returns((string?)null);
        ScrobbleAccountService sut = _support.BuildAccounts();

        // Act
        EScrobbleAccountState state = sut.GetState(EScrobbleService.ListenBrainz);

        // Assert
        Assert.Equal(EScrobbleAccountState.Disconnected, state);
    }

    [Fact(DisplayName = "reconnect_required_is_only_set_on_a_connected_service")]
    public void MarkReconnectRequired_ConnectedService_ChangesStateOnce()
    {
        // Arrange
        ScrobbleAccountService sut = _support.BuildAccounts();
        var states = new List<ScrobbleAccountStateChanged>();
        using IDisposable subscription = _support.Messenger.Subscribe<ScrobbleAccountStateChanged>(states.Add);

        // Act
        sut.MarkReconnectRequired(EScrobbleService.ListenBrainz);
        sut.MarkReconnectRequired(EScrobbleService.ListenBrainz);

        // Assert
        Assert.Equal(EScrobbleAccountState.ReconnectRequired, sut.GetState(EScrobbleService.ListenBrainz));
        Assert.Single(states);
    }
}