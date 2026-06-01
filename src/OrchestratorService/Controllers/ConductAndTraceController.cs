using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using OrchestratorService.Services.Narrative;
using SharedLibrary.Models;
using SharedLibrary.Narrative.Conducting;

namespace OrchestratorService.Controllers;

/// <summary>
/// BNOS Phase I §H-4 follow-up — first live caller of
/// <see cref="IConductAndTraceWorkflow"/>.
///
/// <para>
/// Exposes the conduct + (optional, gated) trace-publish composition as
/// an HTTP surface so operators / integration harnesses can drive it
/// end-to-end without a full pipeline job. The route is intentionally
/// distinct from <c>/api/conductor/...</c> (NarrativeService) and
/// <c>/api/audience-traces/...</c> (NarrativeService) — those remain
/// the protected single-writer surfaces. This endpoint is purely an
/// orchestration shim that forwards to the existing workflow.
/// </para>
///
/// <para>
/// Locks honoured:
/// <list type="bullet">
///   <item>ADR-0012 — conductor chokepoint untouched (this controller never speaks HTTP itself).</item>
///   <item>ADR-0010 — single writer chain unchanged (publish still flows via the one HTTP path).</item>
///   <item>§K rule #5 — no shadow path; this is the orchestration-side caller of the existing workflow.</item>
///   <item>Trace publish remains gated by <c>OrchestratorService:AudienceTracePublishing:Enabled</c>.</item>
/// </list>
/// </para>
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/orchestrator/conduct-and-trace")]
public sealed class ConductAndTraceController : ControllerBase
{
    private readonly IConductAndTraceWorkflow _workflow;
    private readonly ILogger<ConductAndTraceController> _logger;

    public ConductAndTraceController(
        IConductAndTraceWorkflow workflow,
        ILogger<ConductAndTraceController> logger)
    {
        _workflow = workflow ?? throw new ArgumentNullException(nameof(workflow));
        _logger   = logger   ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Run conduct + (optional) trace publish in one call.
    /// </summary>
    /// <remarks>
    /// <c>NarrativePlanId</c> is optional — when <c>null</c> the workflow
    /// derives a deterministic Guid from <c>(JobId, Conduct.Plan.Id)</c>
    /// so retries dedupe at the natural primary key.
    /// </remarks>
    [HttpPost("execute")]
    [ProducesResponseType(typeof(ApiResponse<ConductAndTraceResponse>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ConductAndTraceResponse>), 400)]
    public async Task<IActionResult> Execute(
        [FromBody] ConductAndTraceHttpRequest? body,
        CancellationToken ct)
    {
        if (body is null)
            return BadRequest(ApiResponse<ConductAndTraceResponse>.Fail("Request body is required."));
        if (body.Conduct is null)
            return BadRequest(ApiResponse<ConductAndTraceResponse>.Fail("Conduct is required."));
        if (body.Conduct.Plan is null)
            return BadRequest(ApiResponse<ConductAndTraceResponse>.Fail("Conduct.Plan is required."));
        if (body.NarrativePlanId.HasValue && body.NarrativePlanId.Value == Guid.Empty)
            return BadRequest(ApiResponse<ConductAndTraceResponse>.Fail(
                "NarrativePlanId, when supplied, must be non-empty. Omit the field to derive deterministically."));

        var workflowRequest = new ConductAndTraceRequest(
            Conduct:         body.Conduct,
            NarrativePlanId: body.NarrativePlanId,
            JobId:           body.JobId);

        try
        {
            var result = await _workflow.ExecuteAsync(workflowRequest, ct);
            var response = new ConductAndTraceResponse(
                ExperiencePlanId: result.ExperiencePlan.PlanId,
                TracesWritten:    result.TracesWritten,
                PublishSkipped:   result.PublishSkipped,
                PublishOutcome:   result.PublishOutcome.ToString());
            return Ok(ApiResponse<ConductAndTraceResponse>.Ok(response));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex,
                "ConductAndTrace request rejected for job {JobId}.", body.JobId);
            return BadRequest(ApiResponse<ConductAndTraceResponse>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Point-in-time snapshot of the in-process workflow counters
    /// (executions / per-outcome counts / traces-written totals).
    /// Cheap, lock-free; intended for the Cinematic IDE soak panel and
    /// quick operator probes. The OTel Meter remains the production
    /// telemetry source.
    /// </summary>
    [HttpGet("diagnostics")]
    [ProducesResponseType(typeof(ApiResponse<ConductAndTraceTelemetrySnapshot>), 200)]
    public IActionResult Diagnostics()
        => Ok(ApiResponse<ConductAndTraceTelemetrySnapshot>.Ok(
            ConductAndTraceTelemetry.Snapshot()));

    /// <summary>
    /// Combined diagnostics view: cumulative all-time snapshot PLUS the
    /// bounded rolling-window failure ratio over the most recent
    /// publish attempts. Lets operators distinguish a long-tail
    /// degradation from a recent recovering burst without needing two
    /// round-trips.
    /// </summary>
    [HttpGet("diagnostics/full")]
    [ProducesResponseType(typeof(ApiResponse<ConductAndTraceFullDiagnostics>), 200)]
    public IActionResult DiagnosticsFull()
        => Ok(ApiResponse<ConductAndTraceFullDiagnostics>.Ok(
            new ConductAndTraceFullDiagnostics(
                AllTime: ConductAndTraceTelemetry.Snapshot(),
                Window:  ConductAndTraceTelemetry.WindowedSnapshot())));

    /// <summary>
    /// Reason-focused diagnostics: Top-N failure reasons (with Share)
    /// for both the all-time snapshot and the rolling window, plus
    /// the failure totals each Top-N is computed against. Lighter
    /// payload than <c>diagnostics/full</c> for dashboards that only
    /// need the "why" view.
    /// </summary>
    [HttpGet("diagnostics/reasons")]
    [ProducesResponseType(typeof(ApiResponse<ConductAndTraceReasonsDiagnostics>), 200)]
    public IActionResult DiagnosticsReasons()
    {
        var s = ConductAndTraceTelemetry.Snapshot();
        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        return Ok(ApiResponse<ConductAndTraceReasonsDiagnostics>.Ok(
            new ConductAndTraceReasonsDiagnostics(
                AllTime: new ConductAndTraceReasonsScope(
                    TotalFailures:  s.Failed,
                    DistinctReasons: s.FailuresByReason.Count,
                    TopReasons:     s.TopFailureReasons),
                Window: new ConductAndTraceReasonsScope(
                    TotalFailures:  w.Failed,
                    DistinctReasons: w.FailureReasons.Count,
                    TopReasons:     w.TopFailureReasons))));
    }
}

/// <summary>
/// HTTP request body for <see cref="ConductAndTraceController.Execute"/>.
/// </summary>
/// <param name="Conduct">Standard conduct request — same shape as ADR-0012.</param>
/// <param name="NarrativePlanId">Optional — derive deterministically when null.</param>
/// <param name="JobId">Job correlation Guid (zero-Guid for ad-hoc).</param>
public sealed record ConductAndTraceHttpRequest(
    ConductionRequest Conduct,
    Guid? NarrativePlanId,
    Guid JobId);

/// <summary>
/// Slim HTTP response — does not echo the entire ExperiencePlan to keep
/// the wire size modest. Operators that need the full plan call the
/// NarrativeService chokepoint directly.
///
/// <para>
/// <see cref="PublishOutcome"/> is the authoritative three-way state
/// ("Skipped" / "Published" / "Failed"). <see cref="PublishSkipped"/>
/// is retained for back-compat with earlier callers.
/// </para>
/// </summary>
public sealed record ConductAndTraceResponse(
    string ExperiencePlanId,
    int TracesWritten,
    bool PublishSkipped,
    string PublishOutcome);

/// <summary>
/// Combined diagnostics payload \u2014 cumulative all-time counters AND
/// the bounded rolling window over the most recent publish attempts.
/// Wire-stable: only ADD fields in future revisions.
/// </summary>
public sealed record ConductAndTraceFullDiagnostics(
    ConductAndTraceTelemetrySnapshot AllTime,
    ConductAndTraceWindowedSnapshot Window);

/// <summary>
/// Reason-focused diagnostics — Top-N failure reasons for both the
/// all-time and rolling-window scopes. Wire-stable: only ADD fields.
/// </summary>
public sealed record ConductAndTraceReasonsDiagnostics(
    ConductAndTraceReasonsScope AllTime,
    ConductAndTraceReasonsScope Window);

/// <summary>
/// One scope of <see cref="ConductAndTraceReasonsDiagnostics"/> —
/// the failure denominator the Top-N's <c>Share</c> values are
/// normalised against, the count of distinct reasons resident in
/// that scope, and the trimmed Top-N list itself.
/// </summary>
public sealed record ConductAndTraceReasonsScope(
    long TotalFailures,
    int  DistinctReasons,
    System.Collections.Generic.IReadOnlyList<ConductAndTraceReasonCount> TopReasons);
