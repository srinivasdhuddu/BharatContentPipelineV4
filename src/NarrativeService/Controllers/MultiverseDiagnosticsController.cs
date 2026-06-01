using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Narrative.Multiverse;

namespace NarrativeService.Controllers;

/// <summary>
/// BNOS Post-G5 — read-only diagnostics surface for the Pareto-Bounded
/// Multiverse loop (C17). Exposes the in-process telemetry snapshot for
/// the Cinematic IDE soak panel and for §H-1 promotion analysis.
///
/// <para>
/// No mutations. No side effects. Pulls from
/// <see cref="MultiverseTelemetry.Snapshot"/> which is a value copy of the
/// rolling counters; production OTel emission goes through the same
/// <see cref="MultiverseTelemetry"/> meter — this endpoint is the ad-hoc
/// human-readable view.
/// </para>
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/diagnostics/multiverse")]
public sealed class MultiverseDiagnosticsController : ControllerBase
{
    /// <summary>Current rolling counters since process start.</summary>
    [HttpGet("snapshot")]
    [ProducesResponseType(typeof(MultiverseTelemetrySnapshot), 200)]
    public ActionResult<MultiverseTelemetrySnapshot> Snapshot()
        => Ok(MultiverseTelemetry.Snapshot());
}
