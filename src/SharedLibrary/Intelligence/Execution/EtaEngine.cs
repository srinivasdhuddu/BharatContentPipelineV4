// STAGE.3 — Gap C: ETA engine + confirmation gate.
// Projects total job duration + cost from an ExperiencePlan.  Estimates
// ≥ thresholds yield a ConfirmationToken the caller MUST echo back to
// proceed (HTTP 202 + Location pattern in the orchestrator).

namespace SharedLibrary.Intelligence.Execution;

/// <summary>
/// Pre-flight ETA over a conducted plan.  Pure function; no I/O.  Queue
/// time is a constant (15 s) until OrchestratorService publishes a real
/// queue-depth signal.
/// </summary>
public interface IEtaEngine
{
    EtaQuote Estimate(ExperiencePlan plan, EtaPolicy? policy = null);
}

/// <summary>Output of <see cref="IEtaEngine.Estimate"/>.</summary>
public sealed record EtaQuote(
    Guid JobId,
    /// <summary>50th-percentile estimate.</summary>
    TimeSpan P50,
    /// <summary>90th-percentile estimate (P50 × 1.6 + asset-fetch slack).</summary>
    TimeSpan P90,
    decimal CostUsd,
    /// <summary>Null = no confirm needed; non-null = caller must echo to proceed.</summary>
    string? ConfirmationToken,
    string Reason);

/// <summary>Tunable thresholds.  Defaults: confirm if &gt; 30 s OR &gt; $2.</summary>
public sealed record EtaPolicy(
    TimeSpan ConfirmDurationThreshold,
    decimal ConfirmCostThresholdUsd)
{
    public static EtaPolicy Default => new(
        ConfirmDurationThreshold: TimeSpan.FromSeconds(30),
        ConfirmCostThresholdUsd: 2.00m);
}

/// <summary>Heuristic ETA — sums per-scene render time + critical-path asset readiness + queue.</summary>
public sealed class HeuristicEtaEngine : IEtaEngine
{
    private const float QueueTimeSeconds = 15f;

    public EtaQuote Estimate(ExperiencePlan plan, EtaPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        policy ??= EtaPolicy.Default;

        // Render duration: sum of expected scene durations.
        var renderSeconds = plan.Scenes.Sum(s => s.ExpectedDurationSeconds);

        // Asset slack: critical-path readiness drives a "wait" component.
        var assetWait = plan.AssetSchedule.CriticalPathReadySeconds;

        var p50Sec = QueueTimeSeconds + assetWait + renderSeconds;
        var p90Sec = QueueTimeSeconds + assetWait + renderSeconds * 1.6f;

        var cost = plan.Scenes.Sum(s => s.ExpectedCostUsd);

        var p50 = TimeSpan.FromSeconds(p50Sec);
        var p90 = TimeSpan.FromSeconds(p90Sec);

        var needsConfirm = p50 > policy.ConfirmDurationThreshold || cost > policy.ConfirmCostThresholdUsd;
        var token = needsConfirm ? Guid.NewGuid().ToString("N") : null;
        var reason = needsConfirm
            ? $"P50={p50.TotalSeconds:0.0}s (threshold {policy.ConfirmDurationThreshold.TotalSeconds:0.0}s) | cost=${cost:0.00} (threshold ${policy.ConfirmCostThresholdUsd:0.00})"
            : "below confirm thresholds";

        return new EtaQuote(plan.JobId, p50, p90, cost, token, reason);
    }
}
