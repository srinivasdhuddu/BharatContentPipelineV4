using System;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Messaging.Idempotency;

/// <summary>
/// Idempotency gate keyed on <see cref="Envelope{T}.MessageId"/>.
/// Implementations MUST be atomic (compare-and-set semantics).
/// Default: Redis SETNX with 7-day TTL (ADR-0006).  Fallback: SQL.
/// </summary>
public interface IProcessedMessageStore
{
    /// <summary>
    /// Atomically marks <paramref name="messageId"/> as seen and returns <c>true</c>
    /// if this is the first time (caller proceeds with the handler).  Returns <c>false</c>
    /// if duplicate (caller MUST ack-and-skip).
    /// </summary>
    Task<bool> TryMarkProcessedAsync(Guid messageId, string consumer, TimeSpan ttl, CancellationToken ct);
}
