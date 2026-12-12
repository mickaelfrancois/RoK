namespace Rok.Application.Features.Scrobbling;

/// <summary>A listen stored in the persistent scrobble queue.</summary>
/// <param name="Id">Row identifier.</param>
/// <param name="Entry">The listen to send.</param>
/// <param name="Attempts">Number of failed send attempts so far.</param>
public sealed record QueuedScrobble(long Id, ScrobbleEntry Entry, int Attempts);