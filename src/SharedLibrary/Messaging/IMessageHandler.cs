using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Messaging;

/// <summary>
/// Consume-side contract.  Implementations MUST be idempotent — duplicate
/// <see cref="Envelope{T}.MessageId"/>s are filtered upstream by
/// <c>IProcessedMessageStore</c> (see ADR-0006 + RELI.3).
/// </summary>
public interface IMessageHandler<T> where T : class
{
    Task HandleAsync(Envelope<T> envelope, CancellationToken ct);
}
