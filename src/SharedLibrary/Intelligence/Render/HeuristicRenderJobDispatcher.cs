// RQ.2 — Heuristic render job dispatcher (cold-start).
// This is a NO-OP dispatcher: it stamps a synthetic outcome so the queue plumbing can be
// exercised end-to-end (lint tests + orchestrator wiring) without a real renderer. The
// actual engine call lands in CinematicRenderService when its IRenderEngine implementations
// are pulled in (RM.x). Cold-start tag: `Source="heuristic-cold-start"` on every outcome.
//
// This separation lets us verify the queue/store/gate triad in isolation, then plug a real
// engine behind the same interface (CompositeRenderJobDispatcher routes by Mode).
using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;

namespace SharedLibrary.Intelligence.Render;

public sealed class HeuristicRenderJobDispatcher : IRenderJobDispatcher
{
    public Task<RenderJobOutcome> DispatchAsync(RenderJob job, CancellationToken ct = default)
    {
        var startedAt = DateTime.UtcNow;

        // Per-mode synthetic duration (matches HeuristicEtaCalculator AI.3 averages).
        var avgMs = job.Mode switch
        {
            RenderMode.Slideshow => 30_000,
            RenderMode.Cinematic2D => 90_000,
            RenderMode.BlenderParametric => 180_000,
            RenderMode.BlenderAutoDirected => 240_000,
            _ => 90_000
        };

        var outcome = new RenderJobOutcome(
            RenderJobId: job.RenderJobId,
            JobId: job.JobId,
            BatchId: job.BatchId,
            Key: job.Key,
            Status: RenderJobStatus.Done,
            OutputPath: System.IO.Path.Combine(job.OutputDirectory, $"scene-{job.SceneNumber:000}.mp4"),
            ErrorReason: null,
            AttemptNumber: job.AttemptNumber,
            DurationMs: avgMs,
            ResolvedAtUtc: startedAt);

        return Task.FromResult(outcome);
    }
}
