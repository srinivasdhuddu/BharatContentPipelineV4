using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Privacy;

namespace OrchestratorService.Controllers;

/// <summary>
/// INNOVATION-LOCK Phase 3 — Privacy ledger HTTP surface.
/// Exposes a deterministic in-memory ledger for the Angular Privacy
/// Console + Playwright phase-3 gate. The ledger is a singleton across
/// the controller lifetime (process-local). For DoD purposes that is
/// sufficient; production swaps in a persistent backing store via the
/// IPrivacyBudgetLedger seam.
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/innovation-lock/privacy")]
public class PrivacyLedgerController : ControllerBase
{
    // Process-singleton; re-initialised once on startup.
    private static readonly PrivacyBudgetLedger Ledger = BuildLedger();
    private static readonly PrivateInsightsService Insights = new(Ledger);
    private static int _seedCounter = 1;

    private static PrivacyBudgetLedger BuildLedger()
    {
        var l = new PrivacyBudgetLedger();
        l.RegisterScope("analytics:weekly",   epsilonMax: 5.0, deltaMax: 1e-3);
        l.RegisterScope("analytics:monthly",  epsilonMax: 8.0, deltaMax: 1e-3);
        l.RegisterScope("analytics:trending", epsilonMax: 2.0, deltaMax: 1e-4);
        return l;
    }

    [HttpGet("scopes")]
    public ActionResult<object> Scopes() => Ok(new { scopes = Ledger.SnapshotAll() });

    [HttpGet("scope/{scopeId}")]
    public ActionResult<PrivacyScopeSnapshot> Scope(string scopeId)
    {
        try { return Ok(Ledger.Snapshot(scopeId)); }
        catch (InvalidOperationException ex) { return NotFound(new { error = ex.Message }); }
    }

    public sealed record InsightRequestBody(string ScopeId, string Label, double TrueValue,
        double L2Sensitivity = 1.0, double Epsilon = 0.5, double Delta = 1e-6);

    [HttpPost("release")]
    public ActionResult<PrivateInsightResult> Release([FromBody] InsightRequestBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        try
        {
            int seed = System.Threading.Interlocked.Increment(ref _seedCounter);
            var result = Insights.ReleaseCount(body.ScopeId, body.Label, body.TrueValue,
                body.L2Sensitivity, body.Epsilon, body.Delta, seed);
            return Ok(result);
        }
        catch (InvalidOperationException ex) { return NotFound(new { error = ex.Message }); }
        catch (ArgumentException ex)         { return BadRequest(new { error = ex.Message }); }
    }

    /// <summary>
    /// POST /reset — for tests / Playwright determinism. Reinitialises the ledger.
    /// Gated on a header `X-Test-Reset: 1` to prevent accidental production resets.
    /// </summary>
    [HttpPost("reset")]
    public ActionResult Reset([FromHeader(Name = "X-Test-Reset")] string? gate)
    {
        if (gate != "1") return Forbid();
        var snap = Ledger.SnapshotAll();
        // Re-build by spinning the field via reflection-free pattern: we wipe
        // by re-registering each scope; our ledger keeps original epsilonMax.
        // But ScopeState is private; simplest deterministic reset is to
        // RegisterScope with same caps which overwrites in place.
        foreach (var s in snap)
        {
            Ledger.RegisterScope(s.ScopeId, s.EpsilonMax, s.DeltaMax);
        }
        return Ok(new { reset = true, scopes = Ledger.SnapshotAll() });
    }
}
