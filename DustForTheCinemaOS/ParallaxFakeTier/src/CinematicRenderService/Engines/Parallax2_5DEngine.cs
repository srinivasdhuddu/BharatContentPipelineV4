// RM.2 — Parallax2_5DEngine: default mode wrap over the same FFmpeg pipeline.
// Mode = Parallax2_5D → ≤ 12 min p50, ≤ $1.00/min.  Supports parallax +
// camera moves + lip-sync (the M5 Keyframe Acting Engine output).

using System.Text.Json;
using CinematicRenderService.Services;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using SharedLibrary.RenderEngines;

namespace CinematicRenderService.Engines;

/// <summary>
/// 2.5D cinematic engine — the workhorse default.  Same FFmpeg backend as
/// <see cref="SlideshowEngine"/>, but the upstream RenderIR carries motion
/// layers, parallax depth maps, and lip-sync phoneme tracks.  RM.5's planner
/// picks this when no override + no Blender quorum.
/// </summary>
public sealed class Parallax2_5DEngine : IRenderEngine
{
    private readonly ICinematicRenderer _renderer;
    private readonly ILogger<Parallax2_5DEngine> _log;

    public Parallax2_5DEngine(ICinematicRenderer renderer, ILogger<Parallax2_5DEngine> log)
    {
        _renderer = renderer;
        _log = log;
    }

    public string EngineId => "cinematic-2_5d-v1";
    public RenderMode Mode => RenderMode.Parallax2_5D;

    public RenderEngineCapabilities Capabilities { get; } = new(
        SupportsParallax:     true,
        Supports3DCharacters: false,
        SupportsCameraMoves:  true,
        SupportsLipSync:      true,
        MaxScenesPerJob:      12,
        CostPerMinuteUsd:     1.00m);

    public Task<RenderEstimate> EstimateAsync(RenderPlan plan, CancellationToken ct)
        => Task.FromResult(new RenderEstimate(
            Duration: TimeSpan.FromMinutes(8),
            CostUsd: 1.00m,
            Confidence: 0.80f));

    public async Task<RenderResult> RenderAsync(RenderPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var ir = LoadIr(plan.RenderIrPath);
        var req = new RenderRequest(plan.JobId, ir);
        _log.LogInformation("Parallax2_5DEngine: dispatching job {JobId} scene {Scene}", plan.JobId, plan.SceneNumber);

        var job = await _renderer.RunAsync(req, ct);
        sw.Stop();

        if (job.Status != RenderStatus.Succeeded)
            throw new InvalidOperationException(
                $"Cinematic 2.5D render failed for job {plan.JobId} scene {plan.SceneNumber}: {job.Error}");

        if (!string.IsNullOrWhiteSpace(job.OutputPath)
            && !string.Equals(job.OutputPath, plan.OutputMp4Path, StringComparison.OrdinalIgnoreCase)
            && File.Exists(job.OutputPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(plan.OutputMp4Path)!);
            File.Copy(job.OutputPath, plan.OutputMp4Path, overwrite: true);
        }

        return new RenderResult(
            JobId: plan.JobId,
            SceneNumber: plan.SceneNumber,
            OutputMp4Path: plan.OutputMp4Path,
            ActualDuration: sw.Elapsed,
            ActualCostUsd: 1.00m * (decimal)Math.Max(1.0, job.DurationSec / 60.0),
            ProducedByEngineId: EngineId);
    }

    internal static RenderIR LoadIr(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("RenderIrPath is required.", nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException($"RenderIR not found: {path}", path);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<RenderIR>(json)
            ?? throw new InvalidOperationException($"RenderIR deserialised to null: {path}");
    }
}
