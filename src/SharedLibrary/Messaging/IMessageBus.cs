using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Messaging;

/// <summary>
/// Publish-side contract for the canonical bus.  Locked by ADR-0006.
/// Implementations MUST publish in confirm-mode and MUST attach the <see cref="Envelope{T}"/>
/// fields as AMQP headers (<c>x-message-id</c>, <c>x-correlation-id</c>, <c>x-schema-version</c>, …).
/// </summary>
public interface IMessageBus
{
    /// <summary>Publish a message to a topic exchange + routing key.</summary>
    /// <param name="exchange">Logical exchange name without prefix (e.g. <c>asset</c>).</param>
    /// <param name="routingKey">Dotted routing key (e.g. <c>asset.script.locked</c>).</param>
    Task PublishAsync<T>(
        string exchange,
        string routingKey,
        Envelope<T> envelope,
        CancellationToken ct = default) where T : class;
}
