// RQ.1 — In-memory render worker pool (cold-start).
// Identical pattern to InMemoryAssetWorkerPool (AI.5). Production swap = HangfireRenderWorkerPool.
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;

namespace SharedLibrary.Intelligence.Render;

public sealed class InMemoryRenderWorkerPool : IRenderWorkerPool
{
    private readonly Channel<RenderJob> _channel;
    private int _depth;

    public InMemoryRenderWorkerPool(int capacity = 256)
    {
        _channel = Channel.CreateBounded<RenderJob>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
    }

    public int CurrentQueueDepth => Volatile.Read(ref _depth);

    public async Task<bool> EnqueueAsync(RenderJob job, CancellationToken ct = default)
    {
        await _channel.Writer.WriteAsync(job, ct).ConfigureAwait(false);
        Interlocked.Increment(ref _depth);
        return true;
    }

    public async Task<RenderJob?> DequeueAsync(CancellationToken ct = default)
    {
        try
        {
            var job = await _channel.Reader.ReadAsync(ct).ConfigureAwait(false);
            Interlocked.Decrement(ref _depth);
            return job;
        }
        catch (ChannelClosedException) { return null; }
    }
}
