using Rok.Domain.Enums;

namespace Rok.Application.Features.Scrobbling;

/// <summary>
/// Sends listens to one scrobbling service. Implementations read the stored secret themselves
/// and never throw: failures are reported through <see cref="ScrobbleSubmitResult"/>.
/// </summary>
public interface IScrobbleServiceClient
{
    /// <summary>Gets the service this client talks to.</summary>
    EScrobbleService Service { get; }

    /// <summary>Gets the maximum number of listens accepted in one <see cref="SubmitAsync"/> call.</summary>
    int MaxBatchSize { get; }

    /// <summary>Tells the service which track is playing now. Best effort: failures are swallowed.</summary>
    /// <param name="track">Track that started playing.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task completing when the call ends.</returns>
    Task UpdateNowPlayingAsync(ScrobbleTrack track, CancellationToken ct);

    /// <summary>Sends a batch of finished listens.</summary>
    /// <param name="entries">Listens to send, at most <see cref="MaxBatchSize"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One result per entry, in the same order, or a global auth-invalid result.</returns>
    Task<ScrobbleSubmitResult> SubmitAsync(IReadOnlyList<ScrobbleEntry> entries, CancellationToken ct);
}