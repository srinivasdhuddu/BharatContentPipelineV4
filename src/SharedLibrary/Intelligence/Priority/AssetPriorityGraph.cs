// INTEL.5 — Asset priority graph (gap 5).
// Tiered + dependency-aware scheduler: render starts as soon as Critical
// assets are ready, even if Secondary/Low are still pending.

namespace SharedLibrary.Intelligence.Priority;

/// <summary>Locked tier ladder.  Numeric values intentionally ordered so
/// <c>(int)Critical &lt; (int)Secondary &lt; (int)Low</c>.</summary>
public enum AssetTier
{
    Critical  = 0,   // main characters, key props — render blocked without these
    Secondary = 1,   // background plates, atmosphere keyframes — render can defer
    Low       = 2,   // variations, alternate angles — best-effort
}

/// <summary>
/// One node in the asset priority DAG.  Persisted to
/// <c>intel.AssetPriorityNodes</c>.
/// </summary>
public sealed record AssetPriorityNode(
    Guid Id,
    Guid JobId,
    /// <summary>Stable key (manifest hash | character name | prop slug).</summary>
    string AssetKey,
    AssetTier Tier,
    /// <summary>Earliest timeline second this asset must be on disk.</summary>
    float EarliestNeededAtSeconds,
    /// <summary>AssetKeys of upstream assets this one depends on.</summary>
    IReadOnlyList<string> DependsOnAssetKeys,
    /// <summary>Estimated fetch/generate time in seconds (used by critical-path solver).</summary>
    float EstimatedFetchSeconds);

/// <summary>Static collection of nodes for one job.</summary>
public sealed record AssetPriorityGraph(Guid JobId, IReadOnlyList<AssetPriorityNode> Nodes);

/// <summary>Per-asset earliest-start schedule.  Persisted to <c>intel.AssetReadinessSchedules</c>.</summary>
public sealed record AssetReadinessEntry(
    string AssetKey,
    AssetTier Tier,
    /// <summary>Earliest fetch/generate start time (CPM longest-path-from-start).</summary>
    float EarliestStartSeconds,
    /// <summary>Latest start without delaying its <c>EarliestNeededAtSeconds</c>.</summary>
    float LatestStartSeconds,
    /// <summary><c>LatestStart - EarliestStart</c>.  Zero ⇒ on the critical path.</summary>
    float SlackSeconds,
    bool IsOnCriticalPath);

public sealed record AssetReadinessSchedule(
    Guid JobId,
    IReadOnlyList<AssetReadinessEntry> Entries,
    /// <summary>Earliest timeline second at which every Critical asset is ready.</summary>
    float CriticalPathReadySeconds,
    DateTimeOffset ComputedAtUtc);
