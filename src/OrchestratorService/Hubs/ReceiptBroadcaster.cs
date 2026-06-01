// RCOS-L2 (KAN-350) — Receipt broadcaster: live fan-out of every published
// receipt to /hubs/receipts/{jobId} SSE subscribers.
//
// Reason-trace namespace: cinema.rcos.receipts.broadcast
//
// Concurrency model: a single bounded Channel per subscriber, full-fanout
// on publish. Slow subscribers are dropped (channel full → unsubscribe);
// determinism guarantees still hold because canonical truth lives in the
// underlying IReceiptBus — the broadcast is a notification only.

using System.Collections.Concurrent;
using System.Threading.Channels;
using SharedLibrary.Receipts;

namespace OrchestratorService.Hubs;

public interface IReceiptBroadcaster
{
    /// <summary>Publish an envelope to every active subscriber. Best-effort.</summary>
    void Publish(ReceiptEnvelope envelope);

    /// <summary>Subscribe to envelopes for a given job. Returns a reader + disposable token.</summary>
    (ChannelReader<ReceiptEnvelope> Reader, IDisposable Subscription) Subscribe(string jobId);
}

public sealed class ReceiptBroadcaster : IReceiptBroadcaster
{
    private const string Ns = "cinema.rcos.receipts.broadcast";
    private readonly ConcurrentDictionary<Guid, Subscriber> _subs = new();

    public void Publish(ReceiptEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        foreach (var sub in _subs.Values)
        {
            if (!string.Equals(sub.JobId, envelope.JobId, StringComparison.Ordinal)) continue;
            // TryWrite — drops if the bounded channel is full. Reason: Ns + ":subscriber-full".
            sub.Channel.Writer.TryWrite(envelope);
        }
    }

    public (ChannelReader<ReceiptEnvelope> Reader, IDisposable Subscription) Subscribe(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException(Ns + ":job-id-empty", nameof(jobId));
        var sub = new Subscriber(jobId, this);
        _subs[sub.Id] = sub;
        return (sub.Channel.Reader, sub);
    }

    private sealed class Subscriber : IDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string JobId { get; }
        public Channel<ReceiptEnvelope> Channel { get; } =
            System.Threading.Channels.Channel.CreateBounded<ReceiptEnvelope>(
                new BoundedChannelOptions(64)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleReader = true,
                    SingleWriter = false,
                });

        private readonly ReceiptBroadcaster _owner;
        public Subscriber(string jobId, ReceiptBroadcaster owner)
        {
            JobId = jobId;
            _owner = owner;
        }

        public void Dispose()
        {
            _owner._subs.TryRemove(Id, out _);
            Channel.Writer.TryComplete();
        }
    }
}
