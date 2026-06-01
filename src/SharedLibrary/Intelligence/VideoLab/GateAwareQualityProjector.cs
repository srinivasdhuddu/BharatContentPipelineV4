// ============================================================================
// GateAwareQualityProjector — Innovation 5.7c6f
// ============================================================================
// ELEVENTH FUSION. Opens the QUALITY AXIS as a parallel fusion track to the
// gate axis. Where 5.7c6 ranks clusters by gate verdict and 5.7c6d boosts by
// urgency, 5.7c6f layers PER-CLUSTER QUALITY AGGREGATION on top of the gate
// ranking and surfaces floor-violation alerts ranked by lane:
//
//   • Fast-lane cluster with any job below quality floor      → Critical
//   • Budget-selected non-fast-lane cluster below floor       → Warn
//   • Review-blocked cluster (no automated dispatch)          → Ok
//
// Why this matters: 5.7c6 says "ship cluster A first because its gates passed";
// 5.7c6f says "yes, but two of its jobs are predicted Poor — manual review
// before fast-laning". Quality and gate now compose without re-running either.
//
// Pure projection over:
//   ClusterAwareBudgetPlan          (5.5d)   — provides JobIds per cluster
//   GateAwareClusterPriorityReport  (5.7c6)  — provides fast-lane / review-blocked
//   IReadOnlyDictionary<Guid,QualityScorePrediction> (5.7) — per-job forecast
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible; NO clock anywhere.
//   §K rule #5 — additive, ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Severity of a quality floor violation. Mirrors CoherenceSeverity ladder.</summary>
public enum QualityViolationSeverity
{
    Ok = 0,
    Warn = 1,
    Critical = 2,
}

/// <summary>One per-cluster quality summary row.</summary>
public sealed record ClusterQualityRanking(
    int ClusterId,
    int MemberCount,
    int JobsWithPrediction,
    double MeanExpectedScore,
    double MinExpectedScore,
    double MaxExpectedScore,
    QualityBand MinBand,
    double FractionBelowFloor,
    bool IsFastLane,
    bool IsReviewBlocked,
    QualityViolationSeverity FloorViolation,
    IReadOnlyList<Guid> BelowFloorJobIds,
    string Reason);

/// <summary>Tunable knobs for 5.7c6f.</summary>
public sealed record GateAwareQualityPolicy(
    double QualityFloor = 0.40,
    int MinPredictionsForVerdict = 1)
{
    public static GateAwareQualityPolicy Default { get; } = new();

    public double QualityFloor { get; init; } = QualityFloor is >= 0 and <= 1
        ? QualityFloor
        : throw new ArgumentOutOfRangeException(nameof(QualityFloor));

    public int MinPredictionsForVerdict { get; init; } = MinPredictionsForVerdict >= 1
        ? MinPredictionsForVerdict
        : throw new ArgumentOutOfRangeException(nameof(MinPredictionsForVerdict));
}

/// <summary>Final envelope.</summary>
public sealed record GateAwareQualityReport(
    IReadOnlyList<ClusterQualityRanking> Rankings,
    IReadOnlyList<int> CriticalClusterIds,
    IReadOnlyList<int> WarnClusterIds,
    int TotalClustersAnalysed,
    int ClustersWithPredictions,
    int CriticalCount,
    int WarnCount,
    string Reason,
    GateAwareQualityPolicy AppliedPolicy);

/// <summary>Pure projection. ELEVENTH FUSION — opens the quality axis.</summary>
public static class GateAwareQualityProjector
{
    private const string Ns = "VL.cog.gate.quality";

    public static GateAwareQualityReport Project(
        GateAwareClusterPriorityReport gateReport,
        ClusterAwareBudgetPlan plan,
        IReadOnlyDictionary<Guid, QualityScorePrediction>? predictions,
        GateAwareQualityPolicy? policy = null)
    {
        if (gateReport is null) throw new ArgumentNullException(nameof(gateReport));
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        policy ??= GateAwareQualityPolicy.Default;
        predictions ??= new Dictionary<Guid, QualityScorePrediction>();

        var fastLaneSet = gateReport.FastLaneClusterIds?.ToHashSet() ?? new HashSet<int>();
        var reviewBlockedSet = gateReport.ReviewBlockedClusterIds?.ToHashSet() ?? new HashSet<int>();
        var clustersById = plan.ClusterSelections.ToDictionary(c => c.ClusterId);

        var rankings = new List<ClusterQualityRanking>(capacity: clustersById.Count);
        var criticalIds = new List<int>();
        var warnIds = new List<int>();
        var clustersWithPredictions = 0;

        foreach (var (clusterId, sel) in clustersById.OrderBy(kv => kv.Key))
        {
            var memberJobIds = sel.JobIds ?? (IReadOnlyList<Guid>)Array.Empty<Guid>();
            var perJob = memberJobIds
                .Where(predictions.ContainsKey)
                .Select(id => (Id: id, Pred: predictions[id]))
                .ToList();

            bool isFastLane = fastLaneSet.Contains(clusterId);
            bool isReviewBlocked = reviewBlockedSet.Contains(clusterId);

            if (perJob.Count < policy.MinPredictionsForVerdict)
            {
                rankings.Add(new ClusterQualityRanking(
                    ClusterId:           clusterId,
                    MemberCount:         sel.MemberCount,
                    JobsWithPrediction:  perJob.Count,
                    MeanExpectedScore:   0.0,
                    MinExpectedScore:    0.0,
                    MaxExpectedScore:    0.0,
                    MinBand:             QualityBand.Poor,
                    FractionBelowFloor:  0.0,
                    IsFastLane:          isFastLane,
                    IsReviewBlocked:     isReviewBlocked,
                    FloorViolation:      QualityViolationSeverity.Ok,
                    BelowFloorJobIds:    Array.Empty<Guid>(),
                    Reason:              $"{Ns}: insufficient predictions (have={perJob.Count}, need={policy.MinPredictionsForVerdict})"));
                continue;
            }

            clustersWithPredictions++;

            var scores = perJob.Select(p => p.Pred.ExpectedScore).ToList();
            var minBand = perJob.Min(p => p.Pred.Band);
            var below = perJob.Where(p => p.Pred.ExpectedScore < policy.QualityFloor)
                              .OrderBy(p => p.Id)
                              .Select(p => p.Id)
                              .ToList();

            var fraction = (double)below.Count / perJob.Count;

            QualityViolationSeverity violation;
            string verdictNote;
            if (below.Count == 0)
            {
                violation = QualityViolationSeverity.Ok;
                verdictNote = "no floor violations";
            }
            else if (isFastLane)
            {
                violation = QualityViolationSeverity.Critical;
                verdictNote = $"fast-laned with {below.Count} sub-floor job(s)";
                criticalIds.Add(clusterId);
            }
            else if (sel.Selected && !isReviewBlocked)
            {
                violation = QualityViolationSeverity.Warn;
                verdictNote = $"selected with {below.Count} sub-floor job(s)";
                warnIds.Add(clusterId);
            }
            else
            {
                // Review-blocked or rejected → no automated dispatch, sub-floor is informational
                violation = QualityViolationSeverity.Ok;
                verdictNote = $"{below.Count} sub-floor job(s) but review-blocked / rejected (no dispatch)";
            }

            rankings.Add(new ClusterQualityRanking(
                ClusterId:           clusterId,
                MemberCount:         sel.MemberCount,
                JobsWithPrediction:  perJob.Count,
                MeanExpectedScore:   scores.Average(),
                MinExpectedScore:    scores.Min(),
                MaxExpectedScore:    scores.Max(),
                MinBand:             minBand,
                FractionBelowFloor:  fraction,
                IsFastLane:          isFastLane,
                IsReviewBlocked:     isReviewBlocked,
                FloorViolation:      violation,
                BelowFloorJobIds:    below,
                Reason:              $"{Ns}: {verdictNote}; mean={scores.Average():F3} min={scores.Min():F3} band>={minBand}"));
        }

        var reason = $"{Ns}: clusters={rankings.Count} with-predictions={clustersWithPredictions} crit={criticalIds.Count} warn={warnIds.Count}";

        return new GateAwareQualityReport(
            Rankings:                rankings,
            CriticalClusterIds:      criticalIds.OrderBy(id => id).ToArray(),
            WarnClusterIds:          warnIds.OrderBy(id => id).ToArray(),
            TotalClustersAnalysed:   rankings.Count,
            ClustersWithPredictions: clustersWithPredictions,
            CriticalCount:           criticalIds.Count,
            WarnCount:               warnIds.Count,
            Reason:                  reason,
            AppliedPolicy:           policy);
    }
}
