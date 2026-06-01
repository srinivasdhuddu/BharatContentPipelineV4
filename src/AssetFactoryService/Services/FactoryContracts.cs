using SharedLibrary.Models.World;

namespace AssetFactoryService.Services;

/// <summary>
/// Single plan item requesting a concrete asset.  Mirrors <see cref="AssetPlanItem"/>
/// but the factory only needs the fields it actually uses for generation.
/// </summary>
public sealed record FactoryRequest(
    string PlanItemId,
    string Category,             // "image" | "character" | "sprite" | "video" | "voice" | "environment"
    string Name,
    string? Behavior,
    string? Nativity,            // e.g. "indian_rural"
    IReadOnlyList<string> Tags,
    StyleProfile? Style,
    long? Seed = null);          // optional deterministic seed (seed vault)

public enum FactoryOutcome
{
    Generated = 0,        // new asset created
    Reused = 1,           // an existing asset matched above reuse threshold
    MeshDelta = 2,        // composed a delta over an existing base
    Failed = 3            // exceeded retry budget
}

public sealed record FactoryResult(
    FactoryOutcome Outcome,
    AssetRecord? Asset,
    IReadOnlyList<string> Trace,   // human-readable pipeline steps
    int Attempts,
    decimal CostUsd);

/// <summary>
/// Canonical asset record persisted by <see cref="IAssetRegistry"/>.
/// Maps 1:1 to what the planner (SceneIntelligenceService) expects back as
/// <see cref="ExistingAssetCandidate"/> later.
/// </summary>
public sealed record AssetRecord(
    Guid AssetId,
    string Category,
    string Name,
    string? Nativity,
    IReadOnlyList<string> Tags,
    string Path,
    string ContentHash,
    double StyleMatch,
    double NativityMatch,
    bool Verified,
    int UseCount,
    DateTime LastUsedAtUtc,
    double PerformanceScore,
    Guid? BaseAssetId,                         // non-null = delta in Asset Mesh
    IReadOnlyList<string>? AppliedDeltas,      // delta ids layered over the base
    long? Seed);

public interface IAssetFactory
{
    Task<FactoryResult> ProduceAsync(FactoryRequest request, CancellationToken ct = default);
}
