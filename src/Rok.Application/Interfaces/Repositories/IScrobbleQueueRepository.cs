using Rok.Application.Features.Scrobbling;
using Rok.Domain.Enums;

namespace Rok.Application.Interfaces.Repositories;

/// <summary>
/// Persistent queue of listens waiting to be sent to scrobbling services. Implementations must be safe to call
/// from any thread: each call uses its own short-lived database connection.
/// </summary>
public interface IScrobbleQueueRepository
{
    /// <summary>Adds a listen to the queue. A listen already queued for the same service, start instant, artist and title is ignored.</summary>
    /// <param name="entry">The listen to queue.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a row was added, <see langword="false"/> when it was a duplicate.</returns>
    Task<bool> AddAsync(ScrobbleEntry entry, CancellationToken ct);

    /// <summary>Gets the oldest queued listens of a service, ordered by start instant.</summary>
    /// <param name="service">Target service.</param>
    /// <param name="max">Maximum number of rows.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The rows, oldest first.</returns>
    Task<IReadOnlyList<QueuedScrobble>> GetBatchAsync(EScrobbleService service, int max, CancellationToken ct);

    /// <summary>Deletes queued listens.</summary>
    /// <param name="ids">Identifiers of the rows to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are deleted.</returns>
    Task DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    /// <summary>Adds one to the attempt counter of queued listens.</summary>
    /// <param name="ids">Identifiers of the rows to update.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are updated.</returns>
    Task IncrementAttemptsAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    /// <summary>Deletes every queued listen of a service.</summary>
    /// <param name="service">Target service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of deleted rows.</returns>
    Task<int> PurgeAsync(EScrobbleService service, CancellationToken ct);

    /// <summary>Counts the queued listens of a service.</summary>
    /// <param name="service">Target service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of queued rows.</returns>
    Task<int> CountAsync(EScrobbleService service, CancellationToken ct);
}