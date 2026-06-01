// AI.5 — InMemoryAssetWorkerPool (Channel-backed; Hangfire variant lands at AI.x+).
//
// Bounded async queue.  One BackgroundService consumer per pool instance.
// Production AssetIntelligenceService swaps this for HangfireAssetWorkerPool
// (tracker AI.5 row); the contract stays identical so orchestrator code
// doesn't change.

using System.Threading.Channels;

namespace SharedLibrary.Intelligence.Assets;

public sealed class InMemoryAssetWorkerPool : IAssetWorkerPool
{
    private readonly Channel<AssetGenerationJob> _channel;
    private int _depth;

    public InMemoryAssetWorkerPool(int capacity = 256)
    {
        _channel = Channel.CreateBounded<AssetGenerationJob>(new BoundedChannelOptions(capacity)
        {
            SingleReader = false,
            SingleWriter = false,
            FullMode     = BoundedChannelFullMode.Wait,
        });
    }

    public int CurrentQueueDepth => Volatile.Read(ref _depth);

    public ChannelReader<AssetGenerationJob> Reader => _channel.Reader;

    public async Task EnqueueAsync(AssetGenerationJob job, CancellationToken ct)
    {
        await _channel.Writer.WriteAsync(job, ct).ConfigureAwait(false);
        Interlocked.Increment(ref _depth);
    }

    /// <summary>Called by the consumer after a job is dequeued + processed.</summary>
    internal void NotifyDequeued() => Interlocked.Decrement(ref _depth);
}
