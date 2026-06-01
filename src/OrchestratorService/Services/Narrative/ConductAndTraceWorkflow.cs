using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — default composition of
/// <see cref="INarrativeChokepointClient"/> + <see cref="IAudienceTracePublishClient"/>.
///
/// <para>
/// Pure composition: never speaks HTTP itself, only delegates. Trace failure
/// is logged but does NOT fail the workflow — the conduct result is the
/// authoritative output and traces are best-effort telemetry (ADR-0010 puts
/// IntelligenceService on the side path of the render pipeline, not on the
/// critical path). Conduct failures bubble unchanged.
/// </para>
/// </summary>
public sealed class ConductAndTraceWorkflow : IConductAndTraceWorkflow
{
    /// <summary>Configuration key for the trace-publishing feature flag.</summary>
    public const string PublishEnabledKey = "OrchestratorService:AudienceTracePublishing:Enabled";

    /// <summary>Default for <see cref="PublishEnabledKey"/> when no value is configured.</summary>
    public const bool PublishEnabledDefault = false;

    private readonly INarrativeChokepointClient _conductor;
    private readonly IAudienceTracePublishClient _tracePublisher;
    private readonly INarrativePlanIdMint _planIdMint;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ConductAndTraceWorkflow> _logger;

    public ConductAndTraceWorkflow(
        INarrativeChokepointClient conductor,
        IAudienceTracePublishClient tracePublisher,
        INarrativePlanIdMint planIdMint,
        IConfiguration configuration,
        ILogger<ConductAndTraceWorkflow> logger)
    {
        _conductor      = conductor      ?? throw new ArgumentNullException(nameof(conductor));
        _tracePublisher = tracePublisher ?? throw new ArgumentNullException(nameof(tracePublisher));
        _planIdMint     = planIdMint     ?? throw new ArgumentNullException(nameof(planIdMint));
        _configuration  = configuration  ?? throw new ArgumentNullException(nameof(configuration));
        _logger         = logger         ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ConductAndTraceResult> ExecuteAsync(
        ConductAndTraceRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Conduct);
        ArgumentNullException.ThrowIfNull(request.Conduct.Plan);
        if (request.NarrativePlanId.HasValue && request.NarrativePlanId.Value == Guid.Empty)
            throw new ArgumentException(
                "NarrativePlanId, when supplied, must be non-empty. Pass null to derive deterministically.",
                nameof(request));

        // Resolve the trace key: caller-provided, or deterministically minted.
        var narrativePlanId = request.NarrativePlanId
            ?? _planIdMint.Mint(request.JobId, request.Conduct.Plan.Id);

        // 1. Conduct (critical path — failures bubble).
        var experience = await _conductor.ConductAsync(request.Conduct, ct).ConfigureAwait(false);

        // 2. Publish traces (side path — gated + best-effort).
        var publishEnabled = _configuration.GetValue(PublishEnabledKey, PublishEnabledDefault);
        if (!publishEnabled)
        {
            _logger.LogDebug(
                "Audience-trace publishing disabled (flag {Flag}=false); skipping for plan {PlanId}.",
                PublishEnabledKey, narrativePlanId);
            EmitOutcome(AudienceTracePublishOutcome.Skipped, tracesWritten: null);
            return new ConductAndTraceResult(experience, TracesWritten: 0,
                PublishSkipped: true, PublishOutcome: AudienceTracePublishOutcome.Skipped);
        }

        try
        {
            var written = await _tracePublisher.PublishAsync(
                request.Conduct.Plan, narrativePlanId, request.JobId, ct).ConfigureAwait(false);
            EmitOutcome(AudienceTracePublishOutcome.Published, tracesWritten: written);
            return new ConductAndTraceResult(experience, TracesWritten: written,
                PublishSkipped: false, PublishOutcome: AudienceTracePublishOutcome.Published);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Audience-trace publish failed for plan {PlanId} job {JobId}; conduct result is authoritative.",
                narrativePlanId, request.JobId);
            ConductAndTraceTelemetry.RecordFailure(ex.GetType().Name);
            return new ConductAndTraceResult(experience, TracesWritten: 0,
                PublishSkipped: false, PublishOutcome: AudienceTracePublishOutcome.Failed);
        }
    }

    /// <summary>
    /// Records exactly one counter increment per execution (tagged by
    /// outcome) and one histogram sample only when the publisher actually
    /// ran (Published path). Pure: no IO, no clock, no allocation beyond
    /// the tag pair. Delegates to the central telemetry surface so the
    /// in-process snapshot stays consistent with the OTel emission.
    /// </summary>
    private static void EmitOutcome(AudienceTracePublishOutcome outcome, long? tracesWritten)
    {
        ConductAndTraceTelemetry.RecordOutcome(outcome, tracesWritten);
    }
}
