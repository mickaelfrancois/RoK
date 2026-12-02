using CleanArch.DevKit.Messaging;
using Rok.Application.Messages;

namespace Rok.ViewModels.Player;

/// <summary>
/// Single source of truth of the full-screen state: follows every <see cref="FullScreenMessage"/>, whoever sent it.
/// </summary>
public sealed class FullScreenState : IDisposable
{
    private readonly IMessenger _messenger;
    private readonly IDisposable _subscription;

    public FullScreenState(IMessenger messenger)
    {
        _messenger = messenger;
        _subscription = _messenger.Subscribe<FullScreenMessage>(message => IsFullScreen = message.IsFullScreen);
    }

    public bool IsFullScreen { get; private set; }

    public void Toggle() => Set(!IsFullScreen);

    public void Set(bool isFullScreen)
    {
        IsFullScreen = isFullScreen;
        _messenger.Send(new FullScreenMessage(isFullScreen));
    }

    public void Dispose() => _subscription.Dispose();
}