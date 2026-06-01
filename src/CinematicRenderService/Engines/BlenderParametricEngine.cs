// RM.3 — BlenderParametricEngine: thin wrap that builds a BlenderJobSpec
// and submits it through IBlenderJobService (RabbitMQ-backed at BL.x;
// NotWiredBlenderJobService throws until then).  Caller MUST set archetype/
// environment/camera explicitly via plan rationale or rely on RM.4's
// auto-directed variant for ML-picked presets.

using System.Text.Json;
using SharedLibrary.Enums;
using SharedLibrary.RenderEngines;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Engines;

/// <summary>
/// 3D parametric engine.  Submits a <see cref="BlenderJobSpec"/> to the
/// Blender worker pool and awaits completion.  Default presets used when the
/// plan rationale doesn't pin specific archetype/environment/camera values.
/// </summary>
public class BlenderParametricEngine : IRenderEngine
{
    private readonly IBlenderJobService _blender;
    private readonly ILogger<BlenderParametricEngine> _log;

    public BlenderParametricEngine(IBlenderJobService blender, ILogger<BlenderParametricEngine> log)
    {
        _blender = blender;
        _log = log;
    }

    public virtual string EngineId => "blender-parametric-v1";
    public virtual RenderMode Mode => RenderMode.BlenderParametric;

    public RenderEngineCapabilities Capabilities { get; } = new(
        SupportsParallax:     true,
        Supports3DCharacters: true,
        SupportsCameraMoves:  true,
        SupportsLipSync:      true,
        MaxScenesPerJob:      8,
        CostPerMinuteUsd:     2.50m);

    public Task<RenderEstimate> EstimateAsync(RenderPlan plan, CancellationToken ct)
    {
        // Per docs/perf-budgets.md: BlenderParametric ≤ 35 min p50.  Async
        // queue dominates latency; estimate accounts for typical 5 min queue + 25 min render.
        return Task.FromResult(new RenderEstimate(
            Duration: TimeSpan.FromMinutes(30),
            CostUsd: 2.50m,
            Confidence: 0.65f));
    }

    public async Task<RenderResult> RenderAsync(RenderPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var spec = BuildSpec(plan);
        _log.LogInformation(
            "BlenderParametricEngine: submitting job {JobId} scene {Scene} (archetype={Archetype} env={Env} camera={Cam})",
            plan.JobId, plan.SceneNumber, spec.Archetype, spec.Environment, spec.CameraPreset);

        var completed = await _blender.SubmitAsync(spec, ct);
        sw.Stop();

        if (!completed.Succeeded)
            throw new InvalidOperationException(
                $"Blender render failed for job {plan.JobId} scene {plan.SceneNumber}: {completed.ErrorMessage}");

        return new RenderResult(
            JobId: plan.JobId,
            SceneNumber: plan.SceneNumber,
            OutputMp4Path: completed.OutputMp4Path,
            ActualDuration: completed.ActualDuration == TimeSpan.Zero ? sw.Elapsed : completed.ActualDuration,
            ActualCostUsd: completed.ActualCostUsd,
            ProducedByEngineId: EngineId);
    }

    /// <summary>
    /// Default spec — overridable by <see cref="BlenderAutoDirectedEngine"/> which
    /// substitutes director-picked presets before submitting.
    /// </summary>
    protected virtual BlenderJobSpec BuildSpec(RenderPlan plan)
        => new(
            JobId: plan.JobId,
            SceneNumber: plan.SceneNumber,
            Mode: Mode,
            Archetype: BlenderArchetypes.Devotee,
            Environment: BlenderEnvironments.Studio,
            CameraPreset: BlenderCameraPresets.OrbitWide,
            RenderIrPath: plan.RenderIrPath,
            OutputMp4Path: plan.OutputMp4Path,
            ProceduralIntensity: 0.5f,
            CostCeilingUsd: 5.00m);
}
