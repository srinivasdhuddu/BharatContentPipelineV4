// AI.1/AI.7 — bus-facing contracts for the Asset Intelligence sub-pipeline.
//
// Locked at AI.0.  Sister file `AssetContracts.cs` (CL.9-era) carries the
// AssetFactoryService character/scene generation DTOs in namespace
// SharedLibrary.Models for back-compat; this file owns the AI.x async
// sub-pipeline contracts under the canonical V{N}-versioned namespace
// SharedLibrary.Contracts.Asset.V1.
//
// AssetIntelligenceService is the producer; OrchestratorService +
// CinematicRenderService are consumers of `AssetReadyEvent` (the gate that
// releases render).
//
// Wire-format reminder (per ADR-0006):
//   • Records.  Immutable.  No methods (other than the Key derived prop).
//   • Property names are PascalCase on the wire (System.Text.Json default).
//   • SchemaVersion is carried by the envelope, not the payload.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Contracts.Asset.V1;

/// <summary>Locked asset taxonomy.  String-converted on the EF entity side.</summary>
public enum AssetKind
{
    Character  = 0,
    Background = 1,
    Prop       = 2,
    Voice      = 3,
    Bgm        = 4,   // BGM is the single registry-skip exception (see AI.6 + tracker §3.2 #4).
    Other      = 5,
}

/// <summary>Verdict from <c>IAvailabilityProbe</c> three-stage probe.</summary>
public enum AssetResolutionVerdict
{
    /// <summary>Stage 1 hit — exact (kind, name, styleHash, nativity) match in the registry.</summary>
    ExactKeyHit  = 0,
    /// <summary>Stage 2 hit — CLIP cosine ≥ 0.92 (deferred to MLN.1 — heuristic probe never returns this).</summary>
    CosineHit    = 1,
    /// <summary>Stage 3 hit — LLM "story-fit" greenlight (deferred to AI.8 — heuristic probe never returns this).</summary>
    StoryFitHit  = 2,
    /// <summary>No hit — must be generated.  Becomes a queued <c>AssetGenerationJob</c>.</summary>
    Miss         = 3,
}

/// <summary>One row of the <c>AssetManifest</c>.  Stable key = (Kind, Name, Nativity, StyleHash).</summary>
public sealed record AssetItem(
    AssetKind Kind,
    string Name,
    string Nativity,
    string StyleHash,
    IReadOnlyList<int> RequiredBySceneNumbers)
{
    /// <summary>Canonical stable key used by the registry + readiness gate.</summary>
    public string Key => $"{Kind}:{Name}:{Nativity}:{StyleHash}";
}

/// <summary>Per-job asset plan.  Persisted to <c>ai.AssetManifests</c>.</summary>
public sealed record AssetManifestV1(
    Guid Id,
    Guid JobId,
    string PrimaryLanguage,
    IReadOnlyList<string> Languages,
    IReadOnlyList<AssetItem> Items,
    DateTime PlannedAtUtc,
    string Source);   // e.g. "heuristic-cold-start" | "gpt-5.2-chat"

/// <summary>Per-(manifest × item) probe outcome.  Persisted to <c>ai.AssetResolutions</c>.</summary>
public sealed record AssetResolution(
    Guid Id,
    Guid JobId,
    Guid ManifestId,
    string AssetItemKey,
    AssetResolutionVerdict Verdict,
    Guid? RegistryAssetId,
    Guid? GenerationJobId,
    DateTime ResolvedAtUtc);

/// <summary>One row of the global library.  Persisted to <c>ai.AssetRegistry</c>.</summary>
public sealed record AssetRegistryEntry(
    Guid Id,
    AssetKind Kind,
    string Name,
    int Version,
    string Nativity,
    string StyleHash,
    string? ClipEmbeddingJson,    // populated at MLN.1 (CLIP onnx)
    float? QualityScore,
        string RelativePath,           // e.g. "characters/<character-slug>/v3/portrait.png"
    DateTime CreatedAtUtc);

/// <summary>UI-shown ETA (locked shape per AI.3 + tracker §3.2 #5).</summary>
public sealed record EtaRange(
    int P50Seconds,
    int P90Seconds,
    string PrimaryLanguage,
    bool NativityWeighted);

// ─── Bus events ────────────────────────────────────────────────────────────────

/// <summary>
/// AI.7 — published by <c>ReadinessGate</c> when every <c>AssetResolution</c> for a
/// job is in a terminal-ready state (ExactKeyHit | CosineHit | StoryFitHit | generated).
/// Routing key: <c>asset.manifest.ready</c>.  Triggers the orchestrator's
/// <c>AssetsPending → RenderReady</c> state transition.
/// </summary>
public sealed record AssetReadyEvent(
    Guid JobId,
    Guid ManifestId,
    int TotalItems,
    int ReusedItems,
    int GeneratedItems,
    DateTime ReadyAtUtc);

/// <summary>
/// AI.5/AI.6 — published by the worker pool when one item finishes generating.
/// Routing key: <c>asset.item.generated</c>.
/// </summary>
public sealed record AssetGeneratedEvent(
    Guid JobId,
    Guid ManifestId,
    string AssetItemKey,
    Guid RegistryAssetId,
    DateTime GeneratedAtUtc);
