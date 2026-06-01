// RCOS-L2 (KAN-350) — Decorator IReceiptBus that forwards every PublishAsync
// to the underlying bus AND notifies the ReceiptBroadcaster so /hubs/receipts
// SSE subscribers see the envelope in real time.
//
// Reason-trace namespace: cinema.rcos.receipts.broadcast

using System.Collections.Immutable;
using SharedLibrary.Receipts;

namespace OrchestratorService.Hubs;

public sealed class BroadcastingReceiptBus : IReceiptBus
{
    private readonly IReceiptBus _inner;
    private readonly IReceiptBroadcaster _broadcaster;

    public BroadcastingReceiptBus(IReceiptBus inner, IReceiptBroadcaster broadcaster)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _broadcaster = broadcaster ?? throw new ArgumentNullException(nameof(broadcaster));
    }

    public async Task PublishAsync(ReceiptEnvelope envelope, CancellationToken ct = default)
    {
        await _inner.PublishAsync(envelope, ct).ConfigureAwait(false);
        // Notify AFTER successful persist so subscribers only see durable receipts.
        _broadcaster.Publish(envelope);
    }

    public Task<ImmutableArray<ReceiptEnvelope>> ListAsync(string jobId, CancellationToken ct = default)
        => _inner.ListAsync(jobId, ct);
}
