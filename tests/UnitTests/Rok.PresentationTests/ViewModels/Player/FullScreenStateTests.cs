using CleanArch.DevKit.Messaging;
using Rok.Application.Messages;
using Rok.ViewModels.Player;

namespace Rok.PresentationTests.ViewModels.Player;

public class FullScreenStateTests
{
    private readonly IMessenger _messenger = new Messenger();

    private List<bool> Record()
    {
        List<bool> sent = [];
        _messenger.Subscribe<FullScreenMessage>(message => sent.Add(message.IsFullScreen));

        return sent;
    }

    [Fact(DisplayName = "toggle_after_external_enter_sends_exit")]
    public void Toggle_AfterExternalEnter_SendsExit()
    {
        // Arrange
        using FullScreenState sut = new(_messenger);
        _messenger.Send(new FullScreenMessage(true));
        List<bool> sent = Record();

        // Act
        sut.Toggle();

        // Assert
        Assert.Equal([false], sent);
        Assert.False(sut.IsFullScreen);
    }

    [Fact(DisplayName = "toggle_after_external_exit_sends_enter")]
    public void Toggle_AfterExternalExit_SendsEnter()
    {
        // Arrange
        using FullScreenState sut = new(_messenger);
        sut.Set(true);
        _messenger.Send(new FullScreenMessage(false));
        List<bool> sent = Record();

        // Act
        sut.Toggle();

        // Assert
        Assert.Equal([true], sent);
        Assert.True(sut.IsFullScreen);
    }

    [Fact(DisplayName = "own_message_does_not_loop")]
    public void Set_SendsExactlyOneMessage()
    {
        // Arrange
        using FullScreenState sut = new(_messenger);
        List<bool> sent = Record();

        // Act
        sut.Set(true);

        // Assert
        Assert.Equal([true], sent);
        Assert.True(sut.IsFullScreen);
    }

    [Fact(DisplayName = "disposed_state_ignores_messages")]
    public void Dispose_StopsFollowingMessages()
    {
        // Arrange
        FullScreenState sut;

        using (sut = new FullScreenState(_messenger))
        {
        }

        // Act
        _messenger.Send(new FullScreenMessage(true));

        // Assert
        Assert.False(sut.IsFullScreen);
    }
}