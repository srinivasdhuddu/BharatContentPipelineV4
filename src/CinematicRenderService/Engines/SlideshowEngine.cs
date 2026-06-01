// RM.1 — SlideshowEngine: thinnest IRenderEngine wrap over the existing
// FFmpeg + RenderIR pipeline.  Mode = Slideshow → ≤ 3 min p50, ≤ $0.50/min.
// No motion graph beyond Ken-Burns; voice + still-image inputs only.

using System.Text.Json;
using CinematicRenderService.Services;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using SharedLibrary.RenderEngines;

namespace CinematicRenderService.Engines;

/// <summary>
/// Slideshow engine — V2 Ken-Burns parity.  Reads a serialized
/// <see cref="RenderIR"/> from <c>plan.RenderIrPath</c>, dispatches it through
/// the shared <see cref="ICinematicRenderer"/>, and rewrites the output to
/// <c>plan.OutputMp4Path</c>.
/// </summary>
public sealed class SlideshowEngine : IRenderEngine
{
    private readonly ICinematicRenderer _renderer;
    private readonly ILogger<SlideshowEngine> _log;

    public SlideshowEngine(ICinematicRenderer renderer, ILogger<SlideshowEngine> log)
    {
        _renderer = renderer;
        _log = log;
    }

    public string EngineId => "slideshow-v1";
    public RenderMode Mode => RenderMode.Slideshow;

    public RenderEngineCapabilities Capabilities { get; } = new(
        SupportsParallax:    false,
        Supports3DCharacters: false,
        SupportsCameraMoves: true,           // Ken-Burns pan/zoom
        SupportsLipSync:     false,
        MaxScenesPerJob:     20,
        CostPerMinuteUsd:    0.30m);

    public Task<RenderEstimate> EstimateAsync(RenderPlan plan, CancellationToken ct)
    {
        // Per docs/perf-budgets.md: Slideshow ≤ 3 min p50.  Pre-flight
        // estimate is conservative — actual = far less for 1-min content.
        return Task.FromResult(new RenderEstimate(
            Duration: TimeSpan.FromMinutes(2),
            CostUsd: 0.30m,
            Confidence: 0.85f));
    }

    public async Task<RenderResult> RenderAsync(RenderPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var ir = LoadIr(plan.RenderIrPath);
        var req = new RenderRequest(plan.JobId, ir);
        _log.LogInformation("SlideshowEngine: dispatching job {JobId} scene {Scene}", plan.JobId, plan.SceneNumber);

        var job = await _renderer.RunAsync(req, ct);
        sw.Stop();

        if (job.Status != RenderStatus.Succeeded)
            throw new InvalidOperationException(
                $"Slideshow render failed for job {plan.JobId} scene {plan.SceneNumber}: {job.Error}");

        // Move/copy output to caller-specified path so callers don't need to
        // know about the renderer's internal layout.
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
            ActualCostUsd: 0.30m * (decimal)Math.Max(1.0, job.DurationSec / 60.0),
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
