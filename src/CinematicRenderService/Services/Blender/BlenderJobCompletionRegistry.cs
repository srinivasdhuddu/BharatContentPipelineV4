// BL.2 — In-process correlation registry for awaiting Blender job completion
// across the async RabbitMQ boundary.  Singleton.  Keys by JobId+SceneNumber.
//
// Lifecycle:
//   1. RabbitMqBlenderJobService.SubmitAsync registers a TCS, publishes the
//      command, awaits the TCS (with cancellation/timeout).
//   2. BlenderCompletionHandler / BlenderFailureHandler resolve the registry,
//      pop the TCS, set result/exception.
//
// In-memory only this batch (M1).  Persistent SQL tracking (`dbo.BlenderJobs`)
// deferred to BL.10 follow-up — until then the only loss-of-state mode is a
// CinematicRenderService restart, which already requires re-publishing pending
// jobs via the saga (RELI.8 RenderHandoffSaga).

using System.Collections.Concurrent;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Services.Blender;

/// <summary>
/// Singleton registry that lets <c>RabbitMqBlenderJobService.SubmitAsync</c>
/// await a <see cref="BlenderJobCompleted"/> result that arrives later via
/// the <c>blender.job.completed</c> / <c>blender.job.failed</c> handlers.
/// </summary>
public sealed class BlenderJobCompletionRegistry
{
    private readonly ConcurrentDictionary<CompletionKey, TaskCompletionSource<BlenderJobCompleted>> _pending = new();

    /// <summary>Compound key — a single job may have multiple scenes outstanding in parallel.</summary>
    public readonly record struct CompletionKey(Guid JobId, int? SceneNumber);

    /// <summary>
    /// Register a pending job and return a <see cref="Task{TResult}"/> that
    /// completes when a matching <c>blender.job.completed</c> /
    /// <c>blender.job.failed</c> event arrives.
    /// </summary>
    public Task<BlenderJobCompleted> Register(Guid jobId, int? sceneNumber, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<BlenderJobCompleted>(TaskCreationOptions.RunContinuationsAsynchronously);
        var key = new CompletionKey(jobId, sceneNumber);
        if (!_pending.TryAdd(key, tcs))
            throw new InvalidOperationException($"BlenderJobCompletionRegistry: duplicate pending key {key}.");
        ct.Register(() =>
        {
            if (_pending.TryRemove(key, out var t))
                t.TrySetCanceled(ct);
        });
        return tcs.Task;
    }

    /// <summary>Signal success — invoked by <c>BlenderCompletionHandler</c>.</summary>
    public bool TryComplete(Guid jobId, int? sceneNumber, BlenderJobCompleted result)
    {
        var key = new CompletionKey(jobId, sceneNumber);
        if (_pending.TryRemove(key, out var tcs))
            return tcs.TrySetResult(result);
        return false;  // unknown job (already cancelled, or we restarted) — handler should be tolerant
    }

    /// <summary>Signal failure — invoked by <c>BlenderFailureHandler</c>.</summary>
    public bool TryFail(Guid jobId, int? sceneNumber, Exception ex)
    {
        var key = new CompletionKey(jobId, sceneNumber);
        if (_pending.TryRemove(key, out var tcs))
            return tcs.TrySetException(ex);
        return false;
    }

    /// <summary>Diagnostic — number of jobs currently awaiting completion.</summary>
    public int PendingCount => _pending.Count;
}
