namespace Rok.Application.Features.Scrobbling;

/// <summary>Sends the persistent scrobble queue to the services.</summary>
public interface IScrobbleQueueFlusher
{
    /// <summary>Asks for a send pass in the background and returns immediately. Never throws.</summary>
    void RequestFlush();
}