// STAGE / RM.0 (pulled forward) — IRenderEngine contract per ADR-0002.
// One interface, four engines (Parallax2_5D, Slideshow, BlenderParametric,
// BlenderAutoDirected).  Concrete engines land at RM.1–RM.4.

using SharedLibrary.Enums;

namespace SharedLibrary.RenderEngines;

/// <summary>
/// The only surface the orchestrator sees per ADR-0002.  Engines are pluggable;
/// adding a fifth = new class + new enum value + new DI registration only.
/// </summary>
public interface IRenderEngine
{
    /// <summary>Stable id for this engine (matches <see cref="RenderMode"/> name).</summary>
    string EngineId { get; }

    /// <summary>The render mode this engine produces.</summary>
    RenderMode Mode { get; }

    /// <summary>Capability matrix — what features this engine supports.</summary>
    RenderEngineCapabilities Capabilities { get; }

    /// <summary>Estimate duration for a render plan.</summary>
    Task<RenderEstimate> EstimateAsync(RenderPlan plan, CancellationToken ct);

    /// <summary>Execute the render.  Throws on failure (caller decides retry/fallback).</summary>
    Task<RenderResult> RenderAsync(RenderPlan plan, CancellationToken ct);
}

/// <summary>What a render engine can do (drives Conductor's mode-fitness check).</summary>
public sealed record RenderEngineCapabilities(
    bool SupportsParallax,
    bool Supports3DCharacters,
    bool SupportsCameraMoves,
    bool SupportsLipSync,
    int MaxScenesPerJob,
    decimal CostPerMinuteUsd);

/// <summary>Input to a render call — the locked plan for one scene or job.</summary>
public sealed record RenderPlan(
    Guid JobId,
    int? SceneNumber,
    RenderMode Mode,
    /// <summary>Path to the on-disk RenderIR JSON (canonical input).</summary>
    string RenderIrPath,
    /// <summary>Where the engine should write its output MP4.</summary>
    string OutputMp4Path,
    /// <summary>Optional rationale from <c>SceneRenderModeDecision</c> (per ADR-0011).</summary>
    string? RationaleJson);

/// <summary>Pre-flight estimate.</summary>
public sealed record RenderEstimate(
    TimeSpan Duration,
    decimal CostUsd,
    /// <summary>0..1 — confidence in the estimate (1 = certain).</summary>
    float Confidence);

/// <summary>Result of a successful render.</summary>
public sealed record RenderResult(
    Guid JobId,
    int? SceneNumber,
    string OutputMp4Path,
    TimeSpan ActualDuration,
    decimal ActualCostUsd,
    /// <summary>Engine id that ultimately produced the bytes (may differ from request after fallback).</summary>
    string ProducedByEngineId);
