using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Innovation 5.7c — Confidence-Gated Auto-Approval Evaluator (★ BENCHMARK).
///
/// Closes the long-parked 4.6 Confidence-Gated Auto-Approval audit gap by fusing
/// 5.7 <see cref="QualityScorePredictor"/> with the lifecycle approval gate. Given a
/// pre-computed <see cref="QualityScorePrediction"/> and an operator's recent approval
/// history for the same intent, decides whether a planned render can SKIP the human
/// review gate (auto-publish) or must route to manual review.
///
/// Three-axis gate (ALL must hold for AutoApprove):
///   (1) ExpectedScore ≥ MinExpectedScore (default 0.80, "Good"-band lower bound)
///   (2) Confidence    ≥ MinConfidence    (default 0.80)
///   (3) Same-intent operator approval rate over a recent window ≥ MinHistoricalApprovalRate
///       (default 0.95) AND window had at least MinHistoricalSamples observations
///
/// Any axis failing routes the decision to <see cref="AutoApprovalDecision.ManualReview"/>
/// with a reason string itemising EVERY failed axis (not just the first) so operators
/// see the full picture, not a single short-circuit failure.
///
/// Pure SharedLibrary; no I/O, no DI, no DB, deterministic. The evaluator does NOT call
/// 5.7 itself — callers pass an already-computed <see cref="QualityScorePrediction"/> so
/// the same prediction can be inspected in the UI before being gated. This separation
/// matches 5.4e's pattern of taking a pre-built <c>BottleneckReport</c> rather than calling
/// the detector itself.
/// </summary>
public static class ConfidenceGatedAutoApprovalEvaluator
{
    /// <summary>
    /// Evaluate whether a planned render qualifies for auto-approval.
    /// </summary>
    /// <param name="prediction">A pre-computed quality prediction from 5.7.</param>
    /// <param name="history">Recent approval history for the SAME (operator, intent) tuple.
    /// Caller is responsible for the slice; the evaluator only filters by recency.</param>
    /// <param name="nowUtc">Current time anchor for the recency window.</param>
    /// <param name="policy">Tunable thresholds; defaults match the parked 4.6 spec.</param>
    public static AutoApprovalReport Evaluate(
        QualityScorePrediction prediction,
        IReadOnlyList<OperatorApprovalSample>? history,
        DateTimeOffset nowUtc,
        AutoApprovalPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(prediction);
        policy ??= AutoApprovalPolicy.Default;

        var safeHistory = history ?? Array.Empty<OperatorApprovalSample>();

        // Recency filter — drop stale samples and future-dated noise.
        var window = safeHistory
            .Where(s => s is not null
                        && s.ObservedAtUtc <= nowUtc
                        && nowUtc - s.ObservedAtUtc <= policy.HistoricalLookback!.Value)
            .ToArray();

        int approved = window.Count(s => s.WasApproved);
        int total = window.Length;
        double approvalRate = total > 0 ? (double)approved / total : 0.0;

        bool scorePass = prediction.ExpectedScore >= policy.MinExpectedScore;
        bool confidencePass = prediction.Confidence >= policy.MinConfidence;
        bool historyPass = total >= policy.MinHistoricalSamples
                           && approvalRate >= policy.MinHistoricalApprovalRate;

        var failed = new List<string>();
        if (!scorePass)
            failed.Add($"score={prediction.ExpectedScore:F2} < {policy.MinExpectedScore:F2}");
        if (!confidencePass)
            failed.Add($"confidence={prediction.Confidence:F2} < {policy.MinConfidence:F2}");
        if (!historyPass)
        {
            if (total < policy.MinHistoricalSamples)
                failed.Add($"history-thin: {total} samples < {policy.MinHistoricalSamples}");
            else
                failed.Add($"approval-rate={approvalRate:F2} < {policy.MinHistoricalApprovalRate:F2}");
        }

        AutoApprovalDecision decision = failed.Count == 0
            ? AutoApprovalDecision.AutoApprove
            : AutoApprovalDecision.ManualReview;

        string reason = failed.Count == 0
            ? $"all gates pass: score={prediction.ExpectedScore:F2}, confidence={prediction.Confidence:F2}, " +
              $"approval-rate={approvalRate:F2} over {total} samples"
            : "manual review required: " + string.Join("; ", failed);

        return new AutoApprovalReport(
            Decision: decision,
            ExpectedScore: prediction.ExpectedScore,
            Confidence: prediction.Confidence,
            HistoricalApprovalRate: approvalRate,
            HistoricalSampleCount: total,
            ScoreGatePassed: scorePass,
            ConfidenceGatePassed: confidencePass,
            HistoricalGatePassed: historyPass,
            FailedGates: failed,
            Reason: reason,
            AppliedPolicy: policy);
    }
}

/// <summary>One historical (operator, intent) approval observation.</summary>
public sealed record OperatorApprovalSample(
    string IntentId,
    bool WasApproved,
    DateTimeOffset ObservedAtUtc)
{
    public string IntentId { get; init; } = !string.IsNullOrWhiteSpace(IntentId)
        ? IntentId
        : throw new ArgumentException("IntentId required.", nameof(IntentId));
}

/// <summary>Auto-approval gate verdict.</summary>
public enum AutoApprovalDecision
{
    /// <summary>All three gates passed; the planner may publish without operator review.</summary>
    AutoApprove = 0,

    /// <summary>At least one gate failed; route to manual review queue.</summary>
    ManualReview = 1
}

/// <summary>Operator-tunable thresholds for the three-axis gate.</summary>
public sealed record AutoApprovalPolicy(
    double MinExpectedScore = 0.80,
    double MinConfidence = 0.80,
    double MinHistoricalApprovalRate = 0.95,
    int MinHistoricalSamples = 30,
    TimeSpan? HistoricalLookback = null)
{
    public static AutoApprovalPolicy Default { get; } = new();

    public double MinExpectedScore { get; init; } = MinExpectedScore is >= 0 and <= 1
        ? MinExpectedScore
        : throw new ArgumentOutOfRangeException(nameof(MinExpectedScore));

    public double MinConfidence { get; init; } = MinConfidence is >= 0 and <= 1
        ? MinConfidence
        : throw new ArgumentOutOfRangeException(nameof(MinConfidence));

    public double MinHistoricalApprovalRate { get; init; } = MinHistoricalApprovalRate is >= 0 and <= 1
        ? MinHistoricalApprovalRate
        : throw new ArgumentOutOfRangeException(nameof(MinHistoricalApprovalRate));

    public int MinHistoricalSamples { get; init; } = MinHistoricalSamples >= 0
        ? MinHistoricalSamples
        : throw new ArgumentOutOfRangeException(nameof(MinHistoricalSamples));

    public TimeSpan? HistoricalLookback { get; init; } = ValidateLookback(HistoricalLookback);

    private static TimeSpan? ValidateLookback(TimeSpan? value)
    {
        if (value is null) return TimeSpan.FromDays(60);
        if (value.Value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(HistoricalLookback));
        return value;
    }
}

/// <summary>Final evaluation surface — full diagnostic envelope, not just the verdict.</summary>
public sealed record AutoApprovalReport(
    AutoApprovalDecision Decision,
    double ExpectedScore,
    double Confidence,
    double HistoricalApprovalRate,
    int HistoricalSampleCount,
    bool ScoreGatePassed,
    bool ConfidenceGatePassed,
    bool HistoricalGatePassed,
    IReadOnlyList<string> FailedGates,
    string Reason,
    AutoApprovalPolicy AppliedPolicy);
