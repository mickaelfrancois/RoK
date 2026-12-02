using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;

namespace Rok.ViewModels.Albums;

/// <summary>
/// Posts the list reloads to the UI thread the view model was created on. Where no UI runtime is available
/// (unit tests) the action runs inline.
/// </summary>
public sealed class ListDispatcher
{
    private readonly DispatcherQueue? _queue;

    private ListDispatcher(DispatcherQueue? queue) => _queue = queue;

    public static ListDispatcher ForCurrentThread()
    {
        try
        {
            return new ListDispatcher(DispatcherQueue.GetForCurrentThread());
        }
        catch (COMException)
        {
            return new ListDispatcher(null);
        }
    }

    public void Enqueue(Action action)
    {
        if (_queue is null)
            action();
        else
            _queue.TryEnqueue(() => action());
    }
}