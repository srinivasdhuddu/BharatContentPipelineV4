// ============================================================================
// CostModel — Innovation 5.9q
// ============================================================================
// 39TH FUSION. 1ST COST-AWARE primitive. Maps a job's render-mode and
// asset characteristics to an estimated CPU cost (in milliseconds) using
// a simple linear cost model:
//
//   cost = baseMs + perAssetMs * assetCount + perSecondMs * durationSeconds
//
// All coefficients live on a `CostModelPolicy` record so operators can
// tune per-cluster.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CostModelPolicy(
    long BaseCostMs = 1_000,
    long PerAssetCostMs = 250,
    long PerSecondCostMs = 100)
{
    public static CostModelPolicy Default { get; } = new();

    public long BaseCostMs { get; init; } = BaseCostMs >= 0
        ? BaseCostMs
        : throw new ArgumentOutOfRangeException(nameof(BaseCostMs));

    public long PerAssetCostMs { get; init; } = PerAssetCostMs >= 0
        ? PerAssetCostMs
        : throw new ArgumentOutOfRangeException(nameof(PerAssetCostMs));

    public long PerSecondCostMs { get; init; } = PerSecondCostMs >= 0
        ? PerSecondCostMs
        : throw new ArgumentOutOfRangeException(nameof(PerSecondCostMs));
}

public sealed record JobCostInputs(int AssetCount, double DurationSeconds);

public sealed record JobCostEstimate(
    long EstimatedCostMs,
    long BaseComponentMs,
    long AssetComponentMs,
    long DurationComponentMs,
    string Reason,
    CostModelPolicy AppliedPolicy);

public static class CostModel
{
    private const string Ns = "VL.cog.cost-model";

    public static JobCostEstimate Estimate(JobCostInputs inputs, CostModelPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.AssetCount < 0) throw new ArgumentOutOfRangeException(nameof(inputs));
        if (inputs.DurationSeconds < 0 || double.IsNaN(inputs.DurationSeconds))
            throw new ArgumentOutOfRangeException(nameof(inputs));

        var p = policy ?? CostModelPolicy.Default;

        var assetComp = p.PerAssetCostMs * inputs.AssetCount;
        var durationComp = (long)Math.Round(p.PerSecondCostMs * inputs.DurationSeconds);
        var total = p.BaseCostMs + assetComp + durationComp;

        return new JobCostEstimate(
            EstimatedCostMs: total,
            BaseComponentMs: p.BaseCostMs,
            AssetComponentMs: assetComp,
            DurationComponentMs: durationComp,
            Reason: $"{Ns}: total={total}ms = base{p.BaseCostMs} + assets{assetComp} + duration{durationComp}.",
            AppliedPolicy: p);
    }
}
