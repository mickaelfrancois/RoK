namespace Rok.PresentationTests.ViewModels;

/// <summary>A real messenger that counts the subscriptions still alive, to prove that a view model releases them.</summary>
internal sealed class CountingMessenger : IMessenger
{
    private readonly Messenger _inner = new();
    private int _active;

    public int ActiveSubscriptions => Volatile.Read(ref _active);

    public IDisposable Subscribe<TMessage>(Action<TMessage> handler)
        => Track(_inner.Subscribe(handler));

    public IDisposable SubscribeAsync<TMessage>(Func<TMessage, CancellationToken, ValueTask> handler)
        => Track(_inner.SubscribeAsync(handler));

    public void Send<TMessage>(TMessage message)
        => _inner.Send(message);

    public Task SendAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
        => _inner.SendAsync(message, cancellationToken);

    private IDisposable Track(IDisposable token)
    {
        Interlocked.Increment(ref _active);

        return new Release(token, () => Interlocked.Decrement(ref _active));
    }

    private sealed class Release(IDisposable token, Action onFirstDispose) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            token.Dispose();

            if (Interlocked.Exchange(ref _released, 1) == 0)
                onFirstDispose();
        }
    }
}