using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.World;

namespace CinematicRenderService.Services;

public sealed record RenderRequest(Guid JobId, RenderIR Ir, IReadOnlyList<Guid>? AssetIds = null);

public sealed record RenderDispatchResult(Guid RenderId, RenderStatus Status);

public interface ICinematicRenderer
{
    /// <summary>Queue a render. Returns immediately; progress tracked via <see cref="IRenderJobStore"/>.</summary>
    RenderDispatchResult Enqueue(RenderRequest req);

    /// <summary>Build + run synchronously (used by tests and inline callers).</summary>
    Task<RenderJob> RunAsync(RenderRequest req, CancellationToken ct);

    FfmpegPlan Plan(RenderRequest req);
}

public sealed class CinematicRenderer : ICinematicRenderer
{
    private readonly IFfmpegCommandBuilder _builder;
    private readonly IFfmpegRunner _runner;
    private readonly IRenderJobStore _store;
    private readonly IPerformanceScoreClient _feedback;
    private readonly ILogger<CinematicRenderer> _log;
    private readonly ICostMeter? _meter;

    public CinematicRenderer(
        IFfmpegCommandBuilder builder,
        IFfmpegRunner runner,
        IRenderJobStore store,
        IPerformanceScoreClient feedback,
        ILogger<CinematicRenderer> log,
        ICostMeter? meter = null)
    {
        _builder = builder;
        _runner  = runner;
        _store   = store;
        _feedback= feedback;
        _log     = log;
        _meter   = meter;
    }

    public FfmpegPlan Plan(RenderRequest req) => _builder.Build(req.Ir, req.JobId);

    public RenderDispatchResult Enqueue(RenderRequest req)
    {
        var job = _store.Create(req.JobId);
        _ = Task.Run(() => RunInternalAsync(job.Id, req, CancellationToken.None));
        return new RenderDispatchResult(job.Id, RenderStatus.Queued);
    }

    public Task<RenderJob> RunAsync(RenderRequest req, CancellationToken ct)
    {
        var job = _store.Create(req.JobId);
        return RunInternalAsync(job.Id, req, ct);
    }

    private async Task<RenderJob> RunInternalAsync(Guid renderId, RenderRequest req, CancellationToken ct)
    {
        _store.Update(renderId, j => j with { Status = RenderStatus.Running });

        FfmpegPlan plan;
        try
        {
            plan = _builder.Build(req.Ir, req.JobId);
            Directory.CreateDirectory(Path.GetDirectoryName(plan.OutputPath)!);
        }
        catch (Exception ex)
        {
            return _store.Update(renderId, j => j with
            {
                Status = RenderStatus.Failed,
                Error = $"plan: {ex.Message}",
                CompletedAt = DateTime.UtcNow
            });
        }

        FfmpegResult result;
        try
        {
            result = await _runner.RunAsync(plan.Arguments, ct);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "ffmpeg exec failed for render {RenderId}", renderId);
            return _store.Update(renderId, j => j with
            {
                Status = RenderStatus.Failed,
                Error = $"exec: {ex.Message}",
                CompletedAt = DateTime.UtcNow
            });
        }

        var ok = result.ExitCode == 0;
        var final = _store.Update(renderId, j => j with
        {
            Status      = ok ? RenderStatus.Succeeded : RenderStatus.Failed,
            OutputPath  = ok ? plan.OutputPath : null,
            Error       = ok ? null : Truncate(result.Stderr, 4096),
            DurationSec = plan.EstimatedDurationSec,
            Elapsed     = result.Elapsed,
            CompletedAt = DateTime.UtcNow,
        });

        // COST.Bridge.Phase3 — emit AFTER the store update so the render record is durable
        // before any meter risk. Render is bookkept as Video/RenderSeconds against
        // Language.English (renders may be primary-language but the asset cost is amortised).
        if (_meter is not null && ok)
        {
            try
            {
                var renderSeconds = (long)Math.Max(1, Math.Ceiling(result.Elapsed.TotalSeconds));
                await _meter.RecordAsync(
                    eventId: Guid.NewGuid(),
                    jobId: req.JobId,
                    language: Language.English,
                    stage: PipelineStage.Video,
                    category: CostCategory.Video,
                    serviceName: "CinematicRenderService",
                    operation: "ffmpeg.render",
                    units: renderSeconds,
                    unitType: CostUnits.RenderSeconds,
                    ct: ct);
            }
            catch (Exception costEx)
            {
                // COST.Bridge: meter.RecordAsync failed — best-effort, never break render flow.
                _log.LogWarning(costEx, "COST.Bridge: meter.RecordAsync failed for render {RenderId}", renderId);
            }
        }

        // Post-render performanceScore feedback — reward := render success (Slice 7 baseline).
        // Slice 8 replaces this with real retention/CTR signal from analytics.
        if (req.AssetIds is { Count: > 0 })
        {
            var reward = ok ? 1.0 : 0.0;
            foreach (var assetId in req.AssetIds.Distinct())
            {
                try
                {
                    await _feedback.SendAsync(new PerformanceSignal(assetId, null, null, null, reward), ct);
                }
                catch { /* best-effort */ }
            }
        }

        return final;
    }

    private static string Truncate(string s, int max) =>
        string.IsNullOrEmpty(s) || s.Length <= max ? s : s[^max..];
}
