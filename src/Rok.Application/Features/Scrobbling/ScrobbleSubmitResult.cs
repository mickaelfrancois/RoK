namespace Rok.Application.Features.Scrobbling;

/// <summary>Result of sending a batch of listens to a scrobbling service.</summary>
/// <param name="IsAuthInvalid">The credentials are rejected: stop sending to this service and keep the queue.</param>
/// <param name="Items">One result per sent listen, in the order of the batch. Empty when <paramref name="IsAuthInvalid"/> is <see langword="true"/>.</param>
/// <param name="RetryAfter">Minimum delay before the next attempt, when the service asked for one.</param>
public sealed record ScrobbleSubmitResult(
    bool IsAuthInvalid,
    IReadOnlyList<ScrobbleItemResult> Items,
    TimeSpan? RetryAfter = null)
{
    /// <summary>Creates the global result for rejected credentials.</summary>
    /// <returns>An auth-invalid result.</returns>
    public static ScrobbleSubmitResult AuthInvalid() => new(true, []);

    /// <summary>Creates a result giving the same outcome to every listen of a batch.</summary>
    /// <param name="count">Number of listens in the batch.</param>
    /// <param name="item">Outcome applied to each listen.</param>
    /// <param name="retryAfter">Minimum delay before the next attempt, if any.</param>
    /// <returns>A result with <paramref name="count"/> identical items.</returns>
    public static ScrobbleSubmitResult ForAll(int count, ScrobbleItemResult item, TimeSpan? retryAfter = null) =>
        new(false, Enumerable.Repeat(item, count).ToArray(), retryAfter);
}