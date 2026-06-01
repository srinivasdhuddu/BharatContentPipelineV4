// RQ.6 — RenderQueueController.
// Operator/orchestrator-facing HTTP surface for the async render queue:
//   • POST /api/render/batches      — enqueue a batch (RenderBatch + RenderJob[])
//   • GET  /api/render/batches/{id} — queue depth + per-key outcomes (live progress)
//
// The queue triad (pool / store / gate) is registered as singleton in Program.cs
// when `RabbitMq:HostName` is configured (sister of BL.2 gating discipline). Without
// the bus the legacy inline `/api/render/render` path stays the active surface.
using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.Render;
using RqRenderJob = SharedLibrary.Contracts.Render.V1.RenderJob;
using RqJobStore = SharedLibrary.Intelligence.Render.IRenderJobStore;

namespace CinematicRenderService.Controllers;

public sealed record RenderBatchRequest(RenderBatch Batch, IReadOnlyList<RqRenderJob> Jobs);

public sealed record RenderBatchStatusResponse(
    Guid BatchId,
    int QueueDepth,
    int TotalJobs,
    int CompletedJobs,
    IReadOnlyList<RenderJobOutcome> Outcomes);

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/render/batches")]
public sealed class RenderQueueController : ControllerBase
{
    private readonly IRenderWorkerPool _pool;
    private readonly RqJobStore _store;
    private readonly IRenderReadinessGate _gate;

    public RenderQueueController(IRenderWorkerPool pool, RqJobStore store, IRenderReadinessGate gate)
    {
        _pool = pool;
        _store = store;
        _gate = gate;
    }

    [HttpPost]
    public async Task<IActionResult> Enqueue([FromBody] RenderBatchRequest request, CancellationToken ct)
    {
        if (request is null || request.Batch is null || request.Jobs is null || request.Jobs.Count == 0)
            return BadRequest("batch + non-empty jobs required");

        if (request.Jobs.Count != request.Batch.TotalJobs)
            return BadRequest($"jobs count {request.Jobs.Count} != batch.TotalJobs {request.Batch.TotalJobs}");

        await _gate.RegisterBatchAsync(request.Batch, ct).ConfigureAwait(false);

        var enqueued = 0;
        foreach (var job in request.Jobs)
        {
            // Idempotent insert: duplicate Key returns false but we still enqueue (the worker's
            // dispatch is the side-effecting boundary; the store is just an audit log).
            await _store.InsertJobAsync(job, ct).ConfigureAwait(false);
            var ok = await _pool.EnqueueAsync(job, ct).ConfigureAwait(false);
            if (ok) enqueued++;
        }

        return Accepted(
            $"/api/render/batches/{request.Batch.BatchId}",
            new { request.Batch.BatchId, request.Batch.JobId, queued = enqueued, total = request.Batch.TotalJobs });
    }

    [HttpGet("{batchId:guid}")]
    public async Task<ActionResult<RenderBatchStatusResponse>> GetStatus(Guid batchId, CancellationToken ct)
    {
        var outcomes = await _store.GetOutcomesForBatchAsync(batchId, ct).ConfigureAwait(false);
        var completed = outcomes.Count(o => o.Status == RenderJobStatus.Done || o.Status == RenderJobStatus.Failed);
        return Ok(new RenderBatchStatusResponse(
            BatchId: batchId,
            QueueDepth: _pool.CurrentQueueDepth,
            TotalJobs: outcomes.Count,
            CompletedJobs: completed,
            Outcomes: outcomes));
    }
}
