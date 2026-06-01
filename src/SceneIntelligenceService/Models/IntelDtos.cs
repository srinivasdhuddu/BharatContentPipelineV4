using SharedLibrary.Models.World;

namespace SceneIntelligenceService.Models;

// ─── /reason ─────────────────────────────────────────────────────────────────
public sealed record ReasonRequest(ScriptLayer Script);
public sealed record ReasonResponse(ReasoningLayer Reasoning);

// ─── /continuity ─────────────────────────────────────────────────────────────
public sealed record ContinuityRequest(ScriptLayer Script, ReasoningLayer Reasoning);
public sealed record ContinuityResponse(ContinuityLayer Continuity);

// ─── /plan ───────────────────────────────────────────────────────────────────
public sealed record PlanRequest(
    ScriptLayer Script,
    ReasoningLayer Reasoning,
    ContinuityLayer Continuity,
    StyleProfile? Style,
    IReadOnlyList<Services.ExistingAssetCandidate>? ExistingAssets);

public sealed record PlanResponse(
    PlanLayer Plan,
    int ReuseCount,
    int RegenerateCount,
    int MissingCount,
    double ReusePercent);

// ─── /worldstate/build ───────────────────────────────────────────────────────
public sealed record BuildWorldStateRequest(
    Guid JobId,
    int Version,
    int? ParentVersion,
    SharedLibrary.Enums.RenderMode RenderModes,
    ScriptLayer Script,
    StyleProfile? Style,
    IReadOnlyList<Services.ExistingAssetCandidate>? ExistingAssets);

public sealed record BuildWorldStateResponse(
    WorldState WorldState,
    int ReuseCount,
    int RegenerateCount,
    int MissingCount,
    decimal EstimatedCostUsd,
    Services.NscLookupResult NscLookup);

// ─── /nsc ────────────────────────────────────────────────────────────────────
public sealed record NscRegisterRequest(WorldState WorldState);
public sealed record NscLookupRequest(WorldState WorldState);
