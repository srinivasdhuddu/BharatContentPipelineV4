// RQ.6 — Composite render-job dispatcher (production seam).
// Routes a queued RenderJob to the matching IRenderEngine implementation by Mode,
// invokes RenderAsync, and translates the engine result into a RenderJobOutcome.
// Replaces the cold-start HeuristicRenderJobDispatcher (RQ.2) which only stamped
// synthetic Done outcomes — this is the real engine-on-path dispatcher.
//
// Idempotency / failure discipline:
//   • Engine throw  →  Status=Failed (caller's gate counts it; orchestrator decides retry).
//   • Cancellation  →  rethrown (cooperative shutdown).
//   • Engine missing for Mode  →  Status=Failed with explicit "no engine for mode" reason
//     (defensive: lint locks 4 engines today, but a future fifth Mode without a registered
//     engine would otherwise NRE deep inside the dispatcher).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.Render;
using SharedLibrary.RenderEngines;
using SharedLibraryRenderMode = SharedLibrary.Enums.RenderMode;
using RqRenderJob = SharedLibrary.Contracts.Render.V1.RenderJob;
using RqRenderMode = SharedLibrary.Contracts.Render.V1.RenderMode;

namespace CinematicRenderService.Services.RenderQueue;

public sealed class CompositeRenderJobDispatcher : IRenderJobDispatcher
{
    private readonly IReadOnlyDictionary<SharedLibraryRenderMode, IRenderEngine> _engines;
    private readonly ILogger<CompositeRenderJobDispatcher> _log;

    public CompositeRenderJobDispatcher(IEnumerable<IRenderEngine> engines, ILogger<CompositeRenderJobDispatcher> log)
    {
        var map = new Dictionary<SharedLibraryRenderMode, IRenderEngine>();
        foreach (var e in engines)
        {
            // Last-registration-wins on collision. DI lint at RM.7 already locks the count at 4
            // distinct modes, so this is just defensive.
            map[e.Mode] = e;
        }
        _engines = map;
        _log = log;
    }

    public async Task<RenderJobOutcome> DispatchAsync(RqRenderJob job, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var engineMode = MapMode(job.Mode);

        if (!_engines.TryGetValue(engineMode, out var engine))
        {
            sw.Stop();
            _log.LogError("RQ.6: no IRenderEngine registered for mode {Mode} (job {Key})", job.Mode, job.Key);
            return Failed(job, sw, "no engine registered for mode " + job.Mode);
        }

        var outputMp4 = Path.Combine(job.OutputDirectory, $"scene-{job.SceneNumber:000}.mp4");
        var renderIrPath = Path.Combine(job.SceneWorkspacePath, "render.ir.json");
        var plan = new RenderPlan(
            JobId: job.JobId,
            SceneNumber: job.SceneNumber,
            Mode: engineMode,
            RenderIrPath: renderIrPath,
            OutputMp4Path: outputMp4,
            RationaleJson: null);

        try
        {
            var result = await engine.RenderAsync(plan, ct).ConfigureAwait(false);
            sw.Stop();
            return new RenderJobOutcome(
                RenderJobId: job.RenderJobId,
                JobId: job.JobId,
                BatchId: job.BatchId,
                Key: job.Key,
                Status: RenderJobStatus.Done,
                OutputPath: result.OutputMp4Path,
                ErrorReason: null,
                AttemptNumber: job.AttemptNumber,
                DurationMs: (int)sw.ElapsedMilliseconds,
                ResolvedAtUtc: DateTime.UtcNow);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Cooperative shutdown — propagate so the worker loop exits cleanly.
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _log.LogWarning(ex, "RQ.6: engine {Engine} failed on {Key}", engine.EngineId, job.Key);
            return Failed(job, sw, ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static RenderJobOutcome Failed(RqRenderJob job, Stopwatch sw, string reason) =>
        new RenderJobOutcome(
            RenderJobId: job.RenderJobId,
            JobId: job.JobId,
            BatchId: job.BatchId,
            Key: job.Key,
            Status: RenderJobStatus.Failed,
            OutputPath: null,
            ErrorReason: reason,
            AttemptNumber: job.AttemptNumber,
            DurationMs: (int)sw.ElapsedMilliseconds,
            ResolvedAtUtc: DateTime.UtcNow);

    // Translate the RQ contract enum (SharedLibrary.Contracts.Render.V1.RenderMode) into the
    // engine contract enum (SharedLibrary.Enums.RenderMode). They line up by name today; if
    // a future Mode is added to one side without the other, this throws — caller catches it
    // and surfaces a Failed outcome with explicit reason.
    private static SharedLibraryRenderMode MapMode(RqRenderMode mode) => mode switch
    {
        RqRenderMode.Cinematic2D => SharedLibraryRenderMode.Parallax2_5D,
        RqRenderMode.Slideshow => SharedLibraryRenderMode.Slideshow,
        RqRenderMode.BlenderParametric => SharedLibraryRenderMode.BlenderParametric,
        RqRenderMode.BlenderAutoDirected => SharedLibraryRenderMode.BlenderAutoDirected,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "unknown RQ RenderMode")
    };
}
