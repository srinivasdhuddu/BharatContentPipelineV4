using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — surfaces the rolling Conduct-and-Trace
/// publish-failure ratio as an ASP.NET <see cref="IHealthCheck"/>.
///
/// <para>
/// SLI definition: <c>FailureRatio = Failed / (Published + Failed)</c>.
/// Skipped is <i>excluded</i> from the denominator — the gate is off
/// in those executions, so failure isn't possible. Below the
/// configured warmup count the check is always <c>Healthy</c> so a
/// freshly started process doesn't flap on a single bad run.
/// </para>
///
/// <para>
/// Pure: reads <see cref="ConductAndTraceTelemetry.Snapshot"/> only;
/// no IO, no clock. Lock-free. §I-2 / §I-4 honoured.
/// Locks honoured: ADR-0010 (read-only), ADR-0012 (chokepoint
/// untouched), §K rule #5 (no shadow path — observes existing
/// counters).
/// </para>
/// </summary>
public sealed class ConductAndTraceHealthCheck : IHealthCheck
{
    /// <summary>
    /// Failure ratio at or above which the check flips
    /// <see cref="HealthStatus.Degraded"/>. Default 0.10 (10%).
    /// </summary>
    public const string DegradedThresholdKey =
        "OrchestratorService:ConductAndTrace:Health:DegradedFailureRatio";
    public const double DegradedThresholdDefault = 0.10;

    /// <summary>
    /// Failure ratio at or above which the check flips
    /// <see cref="HealthStatus.Unhealthy"/>. Default 0.50 (50%).
    /// </summary>
    public const string UnhealthyThresholdKey =
        "OrchestratorService:ConductAndTrace:Health:UnhealthyFailureRatio";
    public const double UnhealthyThresholdDefault = 0.50;

    /// <summary>
    /// Minimum count of <c>Published + Failed</c> attempts before the
    /// check is allowed to flip away from Healthy. Default 5 — keeps
    /// freshly started processes from flapping on a single failure.
    /// </summary>
    public const string WarmupAttemptsKey =
        "OrchestratorService:ConductAndTrace:Health:WarmupAttempts";
    public const long WarmupAttemptsDefault = 5;

    /// <summary>
    /// When <c>true</c> (default), the failure ratio is computed over
    /// the bounded rolling window of the most recent
    /// <see cref="ConductAndTraceTelemetry.WindowCapacity"/> publish
    /// attempts so historic spikes scroll off as the system recovers.
    /// When <c>false</c>, the all-time tally is used \u2014 useful in tests
    /// or for environments that prefer cumulative reporting.
    /// </summary>
    public const string UseRollingWindowKey =
        "OrchestratorService:ConductAndTrace:Health:UseRollingWindow";
    public const bool UseRollingWindowDefault = true;

    private readonly IConfiguration _configuration;

    public ConductAndTraceHealthCheck(IConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var s = ConductAndTraceTelemetry.Snapshot();
        var useWindow = _configuration.GetValue(UseRollingWindowKey, UseRollingWindowDefault);
        long attempts;
        long failedInScope;
        System.Collections.Generic.IReadOnlyDictionary<string, long> reasonsInScope;

        var data = new System.Collections.Generic.Dictionary<string, object>
        {
            ["executions"] = s.Executions,
            ["skipped"]    = s.Skipped,
            ["published"]  = s.Published,
            ["failed"]     = s.Failed,
            ["scope"]      = useWindow ? "window" : "all-time",
        };

        if (useWindow)
        {
            var w = ConductAndTraceTelemetry.WindowedSnapshot();
            attempts        = w.Size;
            failedInScope   = w.Failed;
            reasonsInScope  = w.FailureReasons;
            data["windowCapacity"] = w.Capacity;
            data["windowSize"]     = w.Size;
            data["windowFailed"]   = w.Failed;
        }
        else
        {
            attempts        = s.Published + s.Failed;
            failedInScope   = s.Failed;
            reasonsInScope  = s.FailuresByReason;
        }
        data["attempts"] = attempts;

        // Top reasons: deterministic (count desc, then ordinal-asc) so
        // two probes against the same telemetry state always agree.
        // Surfaced even on Healthy probes so dashboards see a stable
        // shape. Capped at TopReasonsLimit so the wire payload stays
        // bounded even under high failure cardinality.
        var topReasons = ConductAndTraceTelemetry.ComputeTopReasons(reasonsInScope);
        if (topReasons.Count > 0)
        {
            data["dominantReason"]      = topReasons[0].Reason;
            data["dominantReasonCount"] = topReasons[0].Count;
            data["topReasons"]          = topReasons;
        }
        var dominantReason = topReasons.Count > 0 ? topReasons[0].Reason : null;
        var dominantCount  = topReasons.Count > 0 ? topReasons[0].Count  : 0;

        var warmup = _configuration.GetValue(WarmupAttemptsKey, WarmupAttemptsDefault);

        if (attempts < warmup)
            return Task.FromResult(HealthCheckResult.Healthy(
                $"warmup ({attempts}/{warmup} attempts)", data));

        var ratio = (double)failedInScope / attempts;
        data["failureRatio"] = ratio;

        var degraded  = _configuration.GetValue(DegradedThresholdKey,  DegradedThresholdDefault);
        var unhealthy = _configuration.GetValue(UnhealthyThresholdKey, UnhealthyThresholdDefault);

        var reasonSuffix = dominantReason is null
            ? string.Empty
            : $" (top: {dominantReason}×{dominantCount})";

        if (ratio >= unhealthy)
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"publish failure ratio {ratio:P1} ≥ {unhealthy:P1}{reasonSuffix}", data: data));
        if (ratio >= degraded)
            return Task.FromResult(HealthCheckResult.Degraded(
                $"publish failure ratio {ratio:P1} ≥ {degraded:P1}{reasonSuffix}", data: data));

        return Task.FromResult(HealthCheckResult.Healthy(
            $"publish failure ratio {ratio:P1}", data));
    }
}
